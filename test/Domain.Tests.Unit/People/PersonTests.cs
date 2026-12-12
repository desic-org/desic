using AwesomeAssertions;
using Desic.Domain.People;
using System.Text.RegularExpressions;

namespace Desic.Domain.Tests.Unit.People;

public class PersonTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Theory]
    [InlineData(true, "Ann Smith")]
    [InlineData(true, "Zoë Ångström")]
    [InlineData(true, "e\u0301")]
    [InlineData(true, "A")]
    [InlineData(true, "\u0645\u0647\u062F\u06CC\u200C\u0632\u0627\u062F\u0647")] // Persian name with a zero-width non-joiner
    [InlineData(true, "\U0001F469\u200D\U0001F4BB")] // emoji sequence with a zero-width joiner
    [InlineData(false, "")]
    [InlineData(false, "Ann\rSmith")]
    [InlineData(false, "a\0b")]
    [InlineData(false, "a\tb")]
    [InlineData(false, " a")]
    [InlineData(false, "a ")]
    [InlineData(false, "a\n")]
    [InlineData(false, "a\u202Eb")] // right-to-left override
    [InlineData(false, "a\u061Cb")]
    [InlineData(false, "\u3164")]
    [InlineData(false, "a\u0085b")]
    [InlineData(false, "a\u00ADb")]
    [InlineData(false, "a\u115Fb")]
    [InlineData(false, "a\u1160b")]
    [InlineData(false, "a\u180Eb")]
    [InlineData(false, "a\u200Bb")]
    [InlineData(false, "a\u200Eb")]
    [InlineData(false, "a\u200Fb")]
    [InlineData(false, "a\u2028b")]
    [InlineData(false, "a\u2066b")]
    [InlineData(false, "a\u3164b")]
    [InlineData(false, "a\uFEFFb")]
    [InlineData(false, "a\uFFA0b")]
    public void RegexName_Value_ExpectedResult(bool expected, string value)
    {
        Regex.IsMatch(value, Person.RegexName, RegexOptions.None, Timeout).Should().Be(expected);
    }

    [Theory]
    [InlineData(true, "en-US")]
    [InlineData(true, "en")]
    [InlineData(true, "zh-Hant-TW")]
    [InlineData(false, "en_US")]
    [InlineData(false, "e")]
    [InlineData(false, "en-")]
    [InlineData(false, "en-US\n")]
    [InlineData(false, "")]
    public void RegexLocale_Value_ExpectedResult(bool expected, string value)
    {
        Regex.IsMatch(value, Person.RegexLocale, RegexOptions.None, Timeout).Should().Be(expected);
    }

    [Theory]
    [InlineData(true, "UTC")]
    [InlineData(true, "Europe/Amsterdam")]
    [InlineData(true, "America/Argentina/Buenos_Aires")]
    [InlineData(true, "Etc/GMT+5")]
    [InlineData(false, "Europe//Amsterdam")]
    [InlineData(false, "/UTC")]
    [InlineData(false, "UTC/")]
    [InlineData(false, "Europe/Amsterdam\n")]
    [InlineData(false, "")]
    public void RegexTimeZone_Value_ExpectedResult(bool expected, string value)
    {
        Regex.IsMatch(value, Person.RegexTimeZone, RegexOptions.None, Timeout).Should().Be(expected);
    }

    [Theory]
    [InlineData(Person.RegexName, "a", " ")]
    [InlineData(Person.RegexName, "a", "\u200B")]
    [InlineData(Person.RegexLocale, "en", "-")]
    [InlineData(Person.RegexTimeZone, "a", "/")]
    public void Regex_VeryLongInvalidInput_RejectedFast(string pattern, string start, string filler)
    {
        var value = start + string.Concat(Enumerable.Repeat(filler, 100_000));

        Regex.IsMatch(value, pattern, RegexOptions.None, Timeout).Should().BeFalse(); // a RegexMatchTimeoutException would fail the test
    }

    [Fact]
    public void Constants_ExpectedValues()
    {
        Person.MaxLengthDisplayName.Should().Be(200);
        Person.MaxLengthGivenName.Should().Be(100);
        Person.MaxLengthFamilyName.Should().Be(100);
        Person.MaxLengthLocale.Should().Be(35);
        Person.MaxLengthTimeZone.Should().Be(64);
        Person.MaxEmailAddresses.Should().Be(10);
        Person.MaxPhoneNumbers.Should().Be(10);
    }

    [Fact]
    public void ExcludedCharacters_OnlyAsciiEscapes()
    {
        Person.ExcludedCharacters.Should().Be(@"\x00-\x1F\x7F-\x9F\u00AD\u061C\u115F\u1160\u180E\u200B\u200E\u200F\u2028-\u202E\u2060-\u206F\u3164\uFEFF\uFFA0");
        Person.ExcludedCharacters.All(c => c < 0x80).Should().BeTrue();
    }
}
