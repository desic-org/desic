using AwesomeAssertions;
using Desic.Domain.Iso3166Countries;
using Desic.Infrastructure.Data.Iso3166Countries;

namespace Desic.Infrastructure.Tests.Unit.Data.Iso3166Countries;

// reads the real embedded files
public class Iso3166CountriesReaderTests
{
    private const int ExpectedCount = 249;

    private readonly List<Iso3166Country> _countries = [.. Iso3166CountriesReader.Read()];

    [Fact]
    public void Read_EmbeddedFiles_ExpectedCountOfUniqueCountriesThatFit()
    {
        _countries.Should().HaveCount(ExpectedCount);
        _countries.Select(x => x.IsoId).Should().OnlyHaveUniqueItems();
        _countries.Select(x => x.Alpha2).Should().OnlyHaveUniqueItems();
        _countries.Select(x => x.Alpha3).Should().OnlyHaveUniqueItems();
        _countries.Should().AllSatisfy(x =>
        {
            // the filter of the countries relies on lowercase codes
            x.Alpha2.Should().BeLowerCased().And.HaveLength(Iso3166Country.LengthAlpha2);
            x.Alpha3.Should().BeLowerCased().And.HaveLength(Iso3166Country.LengthAlpha3);
            x.Name.Should().NotBeNullOrWhiteSpace().And.Match(y => y.Length <= Iso3166Country.MaxLengthName);
        });
    }

    [Theory]
    [InlineData(4, "af", "afg", "Afghanistan")] // the number has zeros at the start in the file
    [InlineData(104, "mm", "mmr", "Myanmar (Burma)")] // Burma has the same number
    [InlineData(248, "ax", "ala", "Åland Islands")]
    [InlineData(384, "ci", "civ", "Côte d'Ivoire")] // the file has a curly apostrophe
    [InlineData(531, "cw", "cuw", "Curaçao")]
    [InlineData(678, "st", "stp", "São Tomé & Príncipe")]
    [InlineData(792, "tr", "tur", "Türkiye")]
    [InlineData(840, "us", "usa", "United States")]
    public void Read_EmbeddedFiles_ExpectedValues(int isoId, string alpha2, string alpha3, string name)
    {
        var country = _countries.Should().ContainSingle(x => x.IsoId == isoId).Subject;
        (country.Alpha2, country.Alpha3, country.Name).Should().Be((alpha2, alpha3, name));
    }

    [Theory]
    [InlineData("bu")] // Burma, a former country: it has no name
    [InlineData("ac")] // Ascension Island: it has no number
    [InlineData("xk")] // Kosovo: its number is for private use
    public void Read_EmbeddedFiles_CodeThatIsNotACountryLeftOut(string alpha2)
    {
        _countries.Should().NotContain(x => x.Alpha2 == alpha2);
    }
}
