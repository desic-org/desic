using AwesomeAssertions;
using Desic.Domain.IanaTimeZones;
using Desic.Domain.People;
using Desic.Infrastructure.Data.IanaTimeZones;
using Desic.Infrastructure.Data.Iso3166Countries;

namespace Desic.Infrastructure.Tests.Unit.Data.IanaTimeZones;

// reads the real embedded zone.tab
public class IanaTimeZonesReaderTests
{
    private const int ExpectedRecordCount = 419; // with UTC

    private readonly List<IanaTimeZoneRecord> _records = [.. IanaTimeZonesReader.Read()];

    [Fact]
    public void Read_EmbeddedResource_ExpectedCountOfUniqueNamesThatFit()
    {
        _records.Should().HaveCount(ExpectedRecordCount);
        _records.Select(x => x.Name.ToUpperInvariant()).Should().OnlyHaveUniqueItems(); // also without regard to capitals, which the unique index doesn't check
        _records.Should().AllSatisfy(x =>
        {
            x.Name.Should().MatchRegex(Person.RegexTimeZone);
            x.Name.Length.Should().BeLessThanOrEqualTo(IanaTimeZone.MaxLengthName);
            (x.Comments?.Length ?? 0).Should().BeLessThanOrEqualTo(IanaTimeZone.MaxLengthComments);
        });
    }

    [Theory]
    [InlineData("Europe/Amsterdam", "nl", null)]
    [InlineData("America/New_York", "us", "Eastern (most areas)")]
    [InlineData("UTC", null, null)]
    public void Read_EmbeddedResource_ExpectedValues(string name, string? countryAlpha2, string? comments)
    {
        _records.Should().ContainSingle(x => x.Name == name).Which.Should().Be(new IanaTimeZoneRecord(name, countryAlpha2, comments));
    }

    [Fact]
    public void Read_EmbeddedResource_EveryCountryIsSeeded()
    {
        var countries = Iso3166CountriesReader.Read().Select(x => x.Alpha2);
        _records.Where(x => x.Name != "UTC").Select(x => x.CountryAlpha2).Should().NotContainNulls().And.BeSubsetOf(countries);
    }
}
