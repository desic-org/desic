using AwesomeAssertions;
using Desic.Application.Common.Models;
using Desic.Application.IanaTimeZones;
using Desic.Application.IanaTimeZones.List;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.IanaTimeZones.List;

public class ListIanaTimeZonesRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    [Fact]
    public async Task Send_AllInOneRequestAndInPages_SameTimeZonesOrderedByNameWithTheirCountry()
    {
        // act
        var all = await Send(new Pagination { Count = 1000, IncludeTotalCount = true });
        var pages = new List<IanaTimeZoneView>();
        for (var startIndex = 0; startIndex < all.TotalCount; startIndex += 50) pages.AddRange((await Send(new Pagination { StartIndex = startIndex })).Items);

        // assert
        all.Items.Should().HaveCount(all.TotalCount!.Value).And.HaveCountGreaterThan(400);
        pages.Should().BeEquivalentTo(all.Items, x => x.WithStrictOrdering());
        // databases order "-", "_" and "/" in different ways, so only names without a difference in those are compared
        all.Items.Select(x => x.Name).Where(x => x is "Africa/Cairo" or "America/Chicago" or "Asia/Tokyo" or "Europe/Amsterdam" or "Europe/Paris" or "UTC")
            .Should().Equal("Africa/Cairo", "America/Chicago", "Asia/Tokyo", "Europe/Amsterdam", "Europe/Paris", "UTC");
        all.Items.Should().ContainSingle(x => x.Name == "Europe/Amsterdam").Which.Should().BeEquivalentTo(new IanaTimeZoneView { Name = "Europe/Amsterdam", CountryAlpha2 = "nl", CountryName = "Netherlands" });
        all.Items.Should().ContainSingle(x => x.Name == "UTC").Which.Should().BeEquivalentTo(new IanaTimeZoneView { Name = "UTC" });
        all.Items.Should().ContainSingle(x => x.Name == "America/New_York").Which.Comments.Should().Be("Eastern (most areas)");
    }

    private async Task<ListIanaTimeZonesResult> Send(Pagination pagination)
        => (await ServiceProvider.GetRequiredService<IMediator>().Send(new ListIanaTimeZonesRequest { Pagination = pagination }, TestContext.Current.CancellationToken)).Value;
}
