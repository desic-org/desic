using AwesomeAssertions;
using Desic.Application.Common.Models;
using Desic.Application.IanaTimeZones;
using Desic.Application.IanaTimeZones.List;
using Desic.Domain.IanaTimeZones;
using Desic.Domain.Iso3166Countries;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Desic.Application.Tests.Unit.IanaTimeZones.List;

public class ListIanaTimeZonesRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private const int MaximumAllowedCount = ListIanaTimeZonesRequestHandler.MaximumAllowedCount;
    private const int TotalCount = MaximumAllowedCount + 10;

    public ListIanaTimeZonesRequestHandlerTests() : base(o => new(o)) { }

    [Theory]
    [InlineData(0, 0, -1, 0)]                                         // negative count treated as 0
    [InlineData(0, 0, 0, 0)]
    [InlineData(0, 1, 1, 0)]
    [InlineData(0, MaximumAllowedCount, MaximumAllowedCount, 0)]
    [InlineData(0, MaximumAllowedCount, MaximumAllowedCount + 1, 0)]  // count capped at the maximum
    [InlineData(0, 1, 1, -1)]                                         // negative start index treated as 0
    [InlineData(1, 1, 1, 1)]
    [InlineData(TotalCount - 1, 1, 10, TotalCount - 1)]               // only the last one is left
    [InlineData(0, 0, 1, TotalCount)]                                 // after the last one
    public async Task Handle_SpecifiedPagination_ExpectedPageOrderedByName(int expectedMinIndex, int expectedCount, int count, int startIndex)
    {
        // arrange: saved in the opposite order
        DbContext.IanaTimeZones.AddRange(Enumerable.Range(0, TotalCount).Reverse().Select(x => new IanaTimeZone { Id = (TotalCount - x).ToGuid(), Name = GetName(x) }));
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act
        var result = await Handle(new Pagination { Count = count, IncludeTotalCount = true, StartIndex = startIndex });

        // assert
        result.Items.Select(x => x.Name).Should().Equal(Enumerable.Range(expectedMinIndex, expectedCount).Select(GetName));
        result.StartIndex.Should().Be(Math.Max(startIndex, 0));
        result.TotalCount.Should().Be(TotalCount);
    }

    [Fact]
    public async Task Handle_CountryDeleted_TimeZoneReturnedWithoutCountry()
    {
        // arrange
        var country = new Iso3166Country { Id = 1.ToGuid(), IsoId = 528, Alpha2 = "nl", Alpha3 = "nld", Name = "Netherlands", DeletedOn = DateTime.UtcNow };
        DbContext.Iso3166Countries.Add(country);
        DbContext.IanaTimeZones.Add(new IanaTimeZone { Id = 1.ToGuid(), Name = "Europe/Amsterdam", CountryId = country.Id });
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act
        var result = await Handle(new Pagination());

        // assert
        result.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(new IanaTimeZoneView { Name = "Europe/Amsterdam" });
    }

    [Fact]
    public async Task Handle_WithAndWithoutCountry_AllReturnedWithTheirCountry()
    {
        // arrange
        var country = new Iso3166Country { Id = 1.ToGuid(), IsoId = 528, Alpha2 = "nl", Alpha3 = "nld", Name = "Netherlands" };
        DbContext.Iso3166Countries.Add(country);
        DbContext.IanaTimeZones.AddRange(
            new IanaTimeZone { Id = 1.ToGuid(), Name = "UTC" },
            new IanaTimeZone { Id = 2.ToGuid(), Name = "Europe/Amsterdam", CountryId = country.Id, Comments = "Comments" });
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act
        var result = await Handle(new Pagination());

        // assert
        result.Should().BeEquivalentTo(new ListIanaTimeZonesResult
        {
            Items =
            [
                new IanaTimeZoneView { Name = "Europe/Amsterdam", CountryAlpha2 = "nl", CountryName = "Netherlands", Comments = "Comments" },
                new IanaTimeZoneView { Name = "UTC" },
            ],
        }, x => x.WithStrictOrderingFor(y => y.Items));
    }

    private static string GetName(int index) => $"Test/Zone{index:0000}";

    private async Task<ListIanaTimeZonesResult> Handle(Pagination pagination)
    {
        var handler = new ListIanaTimeZonesRequestHandler(logger: NullLogger<ListIanaTimeZonesRequestHandler>.Instance, dbContext: DbContext);
        return (await handler.Handle(new ListIanaTimeZonesRequest { Pagination = pagination }, TestContext.Current.CancellationToken)).Value;
    }
}
