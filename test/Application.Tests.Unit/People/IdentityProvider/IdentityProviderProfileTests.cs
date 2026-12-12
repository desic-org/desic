using AwesomeAssertions;
using Desic.Application.People.IdentityProvider;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;

namespace Desic.Application.Tests.Unit.People.IdentityProvider;

public class IdentityProviderProfileTests
{
    private static readonly DateTime Issued = new(2026, 12, 11, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_NoValues_HashOfEmpty()
    {
        // act
        var result = IdentityProviderProfile.Create(null, null, null, null, null, null, false, null, false, null);

        // assert
        result.Hash.Should().Be(IdentityProviderProfile.Empty.Hash);
        result.DisplayName.Should().BeNull();
        result.EmailAddress.Should().BeNull();
    }

    [Fact]
    public void Create_ValidValues_Kept()
    {
        // act
        var result = Full();

        // assert
        result.DisplayName.Should().Be("Ann Smith");
        result.GivenName.Should().Be("Ann");
        result.FamilyName.Should().Be("Smith");
        result.Locale.Should().Be("en-US");
        result.TimeZone.Should().Be("Europe/Amsterdam");
        result.EmailAddress.Should().Be("ann@example.com");
        result.EmailAddressVerified.Should().BeTrue();
        result.PhoneNumber.Should().Be("+14255550100");
        result.PhoneNumberVerified.Should().BeTrue();
        result.TokenIssuedOn.Should().Be(Issued);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a\rb")]
    [InlineData("a\u2028b")]
    [InlineData("a\u202Eb")]
    [InlineData("a\u061Cb")]
    [InlineData("a\u200Bb")]
    [InlineData("a\0b")]
    [InlineData("\u3164")]
    public void Create_InvalidName_Dropped(string name)
    {
        // act
        var result = IdentityProviderProfile.Create(name, name, name, null, null, null, false, null, false, null);

        // assert
        result.DisplayName.Should().BeNull();
        result.GivenName.Should().BeNull();
        result.FamilyName.Should().BeNull();
        result.Hash.Should().Be(IdentityProviderProfile.Empty.Hash);
    }

    [Theory]
    [InlineData("Zoë Ångström")]
    [InlineData("e\u0301")] // combining acute accent
    [InlineData("\u0645\u0647\u062F\u06CC\u200C\u0632\u0627\u062F\u0647")] // contains a zero-width non-joiner
    public void Create_NonAsciiName_Kept(string name)
    {
        // act
        var result = IdentityProviderProfile.Create(name, null, null, null, null, null, false, null, false, null);

        // assert
        result.DisplayName.Should().Be(name);
    }

    [Fact]
    public void Create_SurroundingWhitespace_Trimmed()
    {
        // act
        var result = IdentityProviderProfile.Create(" \tAnn Smith\n ", null, null, " en-US ", " Europe/Amsterdam ", " ann@example.com ", true, null, false, null);

        // assert
        result.DisplayName.Should().Be("Ann Smith");
        result.Locale.Should().Be("en-US");
        result.TimeZone.Should().Be("Europe/Amsterdam");
        result.EmailAddress.Should().Be("ann@example.com");
    }

    [Fact]
    public void Create_LocaleWithUnderscore_Hyphen() => IdentityProviderProfile.Create(null, null, null, "en_US", null, null, false, null, false, null).Locale.Should().Be("en-US");

    [Theory]
    [InlineData("+1 (425) 555-0100", "+14255550100")]
    [InlineData("+1.425.555.0100", "+14255550100")]
    [InlineData("+14255550100", "+14255550100")]
    public void Create_PhoneNumberWithSeparators_Cleaned(string number, string expected)
        => IdentityProviderProfile.Create(null, null, null, null, null, null, false, number, false, null).PhoneNumber.Should().Be(expected);

    [Theory]
    [InlineData("+44 (0)20 7946 0958")] // without the parentheses a different number: the 0 belongs to it only in some countries
    [InlineData("+39 (0)6 1234 5678")]
    [InlineData("+44 ( 0 )20 7946 0958")]
    public void Create_PhoneNumberWithOptionalZero_DroppedWithItsFlag(string number)
    {
        // act
        var result = IdentityProviderProfile.Create(null, null, null, null, null, null, false, number, true, null);

        // assert
        result.PhoneNumber.Should().BeNull();
        result.PhoneNumberVerified.Should().BeFalse();
    }

    [Theory]
    [InlineData("14255550100")] // no plus
    [InlineData("+0425555010")]
    [InlineData("+1425abc0100")]
    [InlineData("+1234567890123456")] // too long
    [InlineData("tel:+14255550100")]
    public void Create_InvalidPhoneNumber_DroppedWithItsFlag(string number)
    {
        // act
        var result = IdentityProviderProfile.Create(null, null, null, null, null, null, false, number, true, null);

        // assert
        result.PhoneNumber.Should().BeNull();
        result.PhoneNumberVerified.Should().BeFalse();
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("a@b@c")]
    [InlineData("a b@example.com")]
    [InlineData("a@exa\u200Bmple.com")]
    public void Create_InvalidEmailAddress_DroppedWithItsFlag(string address)
    {
        // act
        var result = IdentityProviderProfile.Create(null, null, null, null, null, address, true, null, false, null);

        // assert
        result.EmailAddress.Should().BeNull();
        result.EmailAddressVerified.Should().BeFalse();
    }

    [Theory]
    [InlineData("en US")]
    [InlineData("e")]
    [InlineData("en-")]
    public void Create_InvalidLocale_Dropped(string locale) => IdentityProviderProfile.Create(null, null, null, locale, null, null, false, null, false, null).Locale.Should().BeNull();

    [Theory]
    [InlineData("Europe Amsterdam")]
    [InlineData("Europe//Amsterdam")]
    [InlineData("/UTC")]
    public void Create_InvalidTimeZone_Dropped(string timeZone) => IdentityProviderProfile.Create(null, null, null, null, timeZone, null, false, null, false, null).TimeZone.Should().BeNull();

    [Fact]
    public void Create_VerifiedWithoutValue_False()
    {
        // act
        var result = IdentityProviderProfile.Create(null, null, null, null, null, null, true, null, true, null);

        // assert
        result.EmailAddressVerified.Should().BeFalse();
        result.PhoneNumberVerified.Should().BeFalse();
        result.Hash.Should().Be(IdentityProviderProfile.Empty.Hash);
    }

    [Fact]
    public void Create_ExactlyMaxLength_Kept()
    {
        // arrange
        var local = new string('a', EmailAddress.MaxLengthAddress - "@x".Length);

        // act
        var result = IdentityProviderProfile.Create(
            new string('a', Person.MaxLengthDisplayName), new string('a', Person.MaxLengthGivenName), new string('a', Person.MaxLengthFamilyName),
            "en" + string.Concat(Enumerable.Repeat("-abcdefgh", 3)) + "-abcde", new string('a', Person.MaxLengthTimeZone),
            local + "@x", false, "+" + new string('1', PhoneNumber.MaxLengthNumber - 1), false, null);

        // assert
        result.DisplayName.Should().HaveLength(Person.MaxLengthDisplayName);
        result.GivenName.Should().HaveLength(Person.MaxLengthGivenName);
        result.FamilyName.Should().HaveLength(Person.MaxLengthFamilyName);
        result.Locale.Should().HaveLength(Person.MaxLengthLocale);
        result.TimeZone.Should().HaveLength(Person.MaxLengthTimeZone);
        result.EmailAddress.Should().HaveLength(EmailAddress.MaxLengthAddress);
        result.PhoneNumber.Should().HaveLength(PhoneNumber.MaxLengthNumber);
    }

    [Fact]
    public void Create_OverMaxLength_Dropped()
    {
        // arrange
        var local = new string('a', EmailAddress.MaxLengthAddress - "@x".Length + 1);

        // act
        var result = IdentityProviderProfile.Create(
            new string('a', Person.MaxLengthDisplayName + 1), new string('a', Person.MaxLengthGivenName + 1), new string('a', Person.MaxLengthFamilyName + 1),
            "en" + string.Concat(Enumerable.Repeat("-abcdefgh", 3)) + "-abcdef", new string('a', Person.MaxLengthTimeZone + 1),
            local + "@x", true, "+" + new string('1', PhoneNumber.MaxLengthNumber), true, null);

        // assert
        result.Hash.Should().Be(IdentityProviderProfile.Empty.Hash);
    }

    [Fact]
    public void Hash_EqualValues_Equal() => Full().Hash.Should().Be(Full().Hash);

    [Fact]
    public void Hash_Base64OfSha256_44Characters() => Full().Hash.Should().HaveLength(44);

    [Fact]
    public void Hash_TokenIssuedOnDiffers_Equal() => Full(issuedOn: Issued.AddHours(1)).Hash.Should().Be(Full().Hash);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void Hash_AnyOneValueDiffers_Different(int index)
    {
        // arrange
        string?[] text = ["Ann Smith", "Ann", "Smith", "en-US", "Europe/Amsterdam", "ann@example.com", null, "+14255550100", null];
        bool[] flags = [true, true];
        switch (index)
        {
            case 0: text[0] = "Ann Smyth"; break;
            case 1: text[1] = "Anne"; break;
            case 2: text[2] = "Smyth"; break;
            case 3: text[3] = "en-GB"; break;
            case 4: text[4] = "Europe/Paris"; break;
            case 5: text[5] = "ann@example.org"; break;
            case 6: flags[0] = false; break;
            case 7: text[7] = "+14255550101"; break;
            default: flags[1] = false; break;
        }

        // act
        var result = IdentityProviderProfile.Create(text[0], text[1], text[2], text[3], text[4], text[5], flags[0], text[7], flags[1], Issued);

        // assert
        result.Hash.Should().NotBe(Full().Hash);
    }

    [Fact]
    public void Hash_ValueMovesToNeighbouringField_Different()
    {
        // act
        var given = IdentityProviderProfile.Create(null, "Ann", null, null, null, null, false, null, false, null);
        var family = IdentityProviderProfile.Create(null, null, "Ann", null, null, null, false, null, false, null);

        // assert
        given.Hash.Should().NotBe(family.Hash);
    }

    [Theory]
    [InlineData("h", "h", null, null, false)] // same hash
    [InlineData("h", "h", "2026-12-11T10:00:00Z", "2026-12-11T09:00:00Z", false)]
    [InlineData("h", "other", null, null, false)] // no issue time, a profile was applied (even without a stored issue time)
    [InlineData("h", "other", "2026-12-11T10:00:01Z", "2026-12-11T10:00:00Z", true)] // later
    [InlineData("h", "other", "2026-12-11T10:00:00Z", "2026-12-11T10:00:00Z", false)] // equal
    [InlineData("h", "other", "2026-12-11T09:59:59Z", "2026-12-11T10:00:00Z", false)] // earlier
    [InlineData("h", "other", null, "2026-12-11T10:00:00Z", false)] // no issue time, one applied
    [InlineData("h", "other", "2026-12-11T10:00:00Z", null, true)] // issue time, a hash but no issue time stored
    public void ShouldReplace_HashAndIssueTimes_Decided(string _, string appliedHash, string? issued, string? appliedIssued, bool expected)
    {
        // arrange
        var profile = IdentityProviderProfile.Create("Ann", null, null, null, null, null, false, null, false, Parse(issued));
        var applied = appliedHash == "h" ? profile.Hash : appliedHash;

        // act
        var result = profile.ShouldReplace(applied, Parse(appliedIssued));

        // assert
        result.Should().Be(expected);
    }

    [Fact]
    public void ShouldReplace_NothingAppliedAndValues_True() => Full().ShouldReplace(null, null).Should().BeTrue();

    [Fact]
    public void ShouldReplace_NothingAppliedAndEmptyProfile_False() => IdentityProviderProfile.Empty.ShouldReplace(null, null).Should().BeFalse();

    [Fact]
    public void ShouldReplace_NothingAppliedAndEmptyProfileWithIssueTime_False() => IdentityProviderProfile.Create(null, null, null, null, null, null, false, null, false, new DateTime(2026, 12, 11, 10, 0, 0, DateTimeKind.Utc)).ShouldReplace(null, null).Should().BeFalse();

    [Fact]
    public void Create_InvalidTooLongAndUnusablePhoneValues_DroppedValuesNamedWithoutTheValues()
    {
        // act
        var result = IdentityProviderProfile.Create(new string('a', Person.MaxLengthDisplayName + 1), "\u200B", "  ", "not a locale", "Europe/Amsterdam", "no at sign", true, "+44 (0)20 7946 0958", true, Issued);

        // assert
        result.DroppedValues.Should().BeEquivalentTo(nameof(IdentityProviderProfile.DisplayName), nameof(IdentityProviderProfile.GivenName), nameof(IdentityProviderProfile.Locale), nameof(IdentityProviderProfile.EmailAddress), nameof(IdentityProviderProfile.PhoneNumber)); // not the blank family name, and not the valid time zone
        result.TimeZone.Should().Be("Europe/Amsterdam");
        result.ToString().Should().Contain("DroppedValues: [").And.Contain(nameof(IdentityProviderProfile.PhoneNumber)).And.NotContain("no at sign").And.NotContain("7946");
    }

    [Fact]
    public void Create_OnlyValidValuesOrNone_NoDroppedValues()
    {
        Full().DroppedValues.Should().BeEmpty();
        IdentityProviderProfile.Empty.DroppedValues.Should().BeEmpty();
    }

    [Fact]
    public void Create_DifferentDroppedValues_SameHash() => IdentityProviderProfile.Create("\u200B", null, null, null, null, null, false, null, false, Issued).Hash.Should().Be(IdentityProviderProfile.Empty.Hash);

    [Fact]
    public void ToString_FullProfile_NoValues()
    {
        // act
        var result = Full().ToString();

        // assert
        result.Should().Contain("DisplayName: set").And.Contain("EmailAddress: set").And.Contain("PhoneNumber: set");
        result.Should().NotContain("Ann").And.NotContain("example.com").And.NotContain("4255550100");
        IdentityProviderProfile.Empty.ToString().Should().Contain("DisplayName: not set").And.Contain("EmailAddress: not set");
    }

    private static DateTime? Parse(string? value) => value is null ? null : DateTime.Parse(value, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal);

    private static IdentityProviderProfile Full(DateTime? issuedOn = null)
        => IdentityProviderProfile.Create("Ann Smith", "Ann", "Smith", "en_US", "Europe/Amsterdam", "ann@example.com", true, "+1 (425) 555-0100", true, issuedOn ?? Issued);
}
