using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Iso3166Countries;
using Desic.Application.Iso3166Countries.List;
using Desic.Domain.Iso3166Countries;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Iso3166Countries.List;

public class ListIso3166CountriesRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    [Fact]
    public async Task ListIso3166CountriesRequestSend_ValidRequestWithCount1_1EntityTypeReturned()
    {
        // arrange
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var request = new ListIso3166CountriesRequest
        {
            Pagination = new Pagination
            {
                Count = 1,
                IncludeTotalCount = true,
                StartIndex = 0,
            },
        };

        // act
        var result = await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Items.Count.Should().Be(1);
        result.Value.TotalCount.Should().BeGreaterThan(1);
    }

    [Fact]
    public async Task ListIso3166CountriesRequestSend_ValidRequestWithNonDefaultStartIndexCountAndOrderingMethod_ExpectedResultsOrderedCorrectly()
    {
        // arrange
        var count = 2;
        var startIndex = 1;
        var expectedItems = new List<Iso3166CountryView>
        {
            // these should exist by seeding; see Infrastructure/Data/Iso3166Countries/README.md
            // since startIndex == 1 the first will be skipped: Zimbabwe
            new() { Alpha2 = "zm", Alpha3 = "zmb", IsoId = 894, Name = "Zambia" },
            new() { Alpha2 = "za", Alpha3 = "zaf", IsoId = 710, Name = "South Africa" },
        };
        var expected = new ListIso3166CountriesResult
        {
            StartIndex = startIndex,
            TotalCount = null,
            Items = [.. expectedItems],
        };
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var request = new ListIso3166CountriesRequest
        {
            Pagination = new Pagination
            {
                Count = count,
                IncludeTotalCount = false,
                StartIndex = startIndex,
            },
            OrderingMethod = new OrderingMethod<Iso3166CountriesOrderingProperty>
            {
                OrderBy =
                [
                    new OrderBy<Iso3166CountriesOrderingProperty> { Ascending = false, Property = Iso3166CountriesOrderingProperty.Alpha2 }
                ],
            },
        };

        // act
        var result = await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Should().BeEquivalentTo(expected, opt => opt.WithStrictOrderingFor(x => x.Items).For(x => x.Items).Exclude(x => new { x.Id, x.Created, x.Modified }));
    }

    [Theory]
    [InlineData(null, "usa")]
    [InlineData("US", null)]
    [InlineData(null, "USA")]
    public async Task ListIso3166CountriesRequestSend_ValidRequestWithFilter_ExpectedResult(string? alpha2, string? alpha3)
    {
        // arrange
        var expectedItem = new Iso3166CountryView { Alpha2 = "us", Alpha3 = "usa", IsoId = 840, Name = "United States" };
        var expected = new ListIso3166CountriesResult
        {
            StartIndex = 0,
            TotalCount = null,
            Items = [expectedItem],
        };
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var request = new ListIso3166CountriesRequest
        {
            Pagination = new Pagination
            {
                IncludeTotalCount = false,
            },
            Filter = new() { Alpha2 = alpha2, Alpha3 = alpha3 },
        };

        // act
        var result = await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Should().BeEquivalentTo(expected, opt => opt.For(x => x.Items).Exclude(x => new { x.Id, x.Created, x.Modified }));
    }

    [Theory]
    [InlineData("Switzerland", 1)]
    [InlineData("switzerland", 0)]
    public async Task ListIso3166CountriesRequestSend_Name_OnlyFoundWithTheSameCapitals(string name, int expectedCount)
        => (await GetNames(new Iso3166CountriesFilter { Name = name })).Should().HaveCount(expectedCount);

    [Theory]
    [InlineData("sWITZERLAND", "Switzerland")]
    [InlineData("Åland", "Åland Islands")]
    [InlineData("åland", "Åland Islands")]
    [InlineData("ÅLAND", "Åland Islands")]
    public async Task ListIso3166CountriesRequestSend_NameContainsOtherCapitals_CountryFound(string text, string expectedName)
        => (await GetNames(new Iso3166CountriesFilter { NameContains = text })).Should().Equal(expectedName);

    [Fact]
    public async Task ListIso3166CountriesRequestSend_NameContainsWithApostropheOfKeyboard_CountryFound()
        => (await GetNames(new Iso3166CountriesFilter { NameContains = "d'Ivoire" })).Should().Equal("Côte d'Ivoire");

    [Fact]
    public async Task ListIso3166CountriesRequestSend_NameContainsTooLong_ValidationError()
    {
        var request = new ListIso3166CountriesRequest { Filter = new Iso3166CountriesFilter { NameContains = new string('a', Iso3166Country.MaxLengthName + 1) } };
        (await ServiceProvider.GetRequiredService<IMediator>().Send(request, TestContext.Current.CancellationToken)).Error.Should().BeOfType<ValidationError>();
    }

    private async Task<IEnumerable<string>> GetNames(Iso3166CountriesFilter filter)
        => (await ServiceProvider.GetRequiredService<IMediator>().Send(new ListIso3166CountriesRequest { Filter = filter }, TestContext.Current.CancellationToken)).Value.Items.Select(x => x.Name);
}
