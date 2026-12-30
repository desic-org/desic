using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.Users;
using Microsoft.Extensions.Options;
using System.Security.Claims;

namespace Desic.Api.Tests.Unit.Common;

public class ExternalIdentityReaderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("sub", "subject")]
    [InlineData("oid", "object-id")]
    public void Read_IssuerAndSubjectClaims_IdentityFromConfiguredSubjectClaim(string subjectClaimType, string expectedSubject)
    {
        // act
        var result = Read(subjectClaimType, new Claim("iss", "issuer"), new Claim("sub", "subject"), new Claim("oid", "object-id"));

        // assert
        result.Should().Be(new ExternalIdentity(Issuer: "issuer", Subject: expectedSubject));
    }

    [Fact]
    public void Read_SubjectClaimMissing_Null() => Read("sub", new Claim("iss", "issuer"), new Claim("oid", "object-id")).Should().BeNull();

    [Fact]
    public void Read_IssuerClaimMissing_Null() => Read("sub", new Claim("sub", "subject")).Should().BeNull();

    [Fact]
    public void ReadProfile_DefaultClaims_ProfileFromClaims()
    {
        // act
        var result = ReadProfile(
            new ExternalIdentityOptions(),
            new Claim("name", "Ann Smith"), new Claim("given_name", "Ann"), new Claim("family_name", "Smith"), new Claim("locale", "en_US"), new Claim("zoneinfo", "Europe/Amsterdam"),
            new Claim("email", "ann@example.com"), new Claim("email_verified", "true"), new Claim("phone_number", "+1 (425) 555-0100"), new Claim("phone_number_verified", "True"));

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
    }

    [Fact]
    public void ReadProfile_NoClaims_Empty() => ReadProfile(new ExternalIdentityOptions()).Hash.Should().Be(Desic.Application.People.IdentityProvider.IdentityProviderProfile.Empty.Hash);

    [Theory]
    [InlineData("true", true)]
    [InlineData("True", true)]
    [InlineData("false", false)]
    [InlineData("yes", false)]
    [InlineData("1", false)]
    public void ReadProfile_VerifiedClaimValue_ParsedAsBoolean(string value, bool expected)
    {
        // act
        var result = ReadProfile(new ExternalIdentityOptions(), new Claim("email", "ann@example.com"), new Claim("email_verified", value));

        // assert
        result.EmailAddressVerified.Should().Be(expected);
    }

    [Fact]
    public void ReadProfile_SeveralValuesOfTheEmailClaim_FirstValueUnverified()
    {
        // act
        var result = ReadProfile(new ExternalIdentityOptions(), new Claim("email", "ann@example.com"), new Claim("email", "other@example.com"), new Claim("email_verified", "true"));

        // assert
        result.EmailAddress.Should().Be("ann@example.com");
        result.EmailAddressVerified.Should().BeFalse();
    }

    [Fact]
    public void ReadProfile_SeveralValuesOfThePhoneNumberClaim_FirstValueUnverified()
    {
        // act
        var result = ReadProfile(new ExternalIdentityOptions(), new Claim("phone_number", "+14255550100"), new Claim("phone_number", "+14255550101"), new Claim("phone_number_verified", "true"));

        // assert
        result.PhoneNumber.Should().Be("+14255550100");
        result.PhoneNumberVerified.Should().BeFalse();
    }

    [Fact]
    public void ReadProfile_SeveralValuesOfTheVerifiedClaims_ValuesUnverified()
    {
        // act
        var result = ReadProfile(
            new ExternalIdentityOptions(),
            new Claim("email", "ann@example.com"), new Claim("email_verified", "true"), new Claim("email_verified", "true"),
            new Claim("phone_number", "+14255550100"), new Claim("phone_number_verified", "true"), new Claim("phone_number_verified", "false"));

        // assert
        result.EmailAddress.Should().Be("ann@example.com");
        result.EmailAddressVerified.Should().BeFalse();
        result.PhoneNumber.Should().Be("+14255550100");
        result.PhoneNumberVerified.Should().BeFalse();
    }

    [Fact]
    public void ReadProfile_VerifiedClaimMissing_False() => ReadProfile(new ExternalIdentityOptions(), new Claim("email", "ann@example.com")).EmailAddressVerified.Should().BeFalse();

    [Fact]
    public void ReadProfile_TwoClaimsOfOneType_FirstUsed() => ReadProfile(new ExternalIdentityOptions(), new Claim("name", "First"), new Claim("name", "Second")).DisplayName.Should().Be("First");

    [Fact]
    public void ReadProfile_RenamedClaim_Read()
    {
        // arrange
        var options = new ExternalIdentityOptions { ProfileClaimTypes = { Locale = "xms_pl" } };

        // act
        var result = ReadProfile(options, new Claim("locale", "en-US"), new Claim("xms_pl", "pl-PL"));

        // assert
        result.Locale.Should().Be("pl-PL");
    }

    [Fact]
    public void ReadProfile_EmptyClaimType_ClaimIgnored()
    {
        // arrange
        var options = new ExternalIdentityOptions { ProfileClaimTypes = { DisplayName = "", EmailVerified = null!, PhoneNumberVerified = " " } };

        // act
        var result = ReadProfile(options, new Claim("name", "Ann"), new Claim("email", "ann@example.com"), new Claim("email_verified", "true"),
            new Claim("phone_number", "+14255550100"), new Claim("phone_number_verified", "true"), new Claim("", "x"));

        // assert
        result.DisplayName.Should().BeNull();
        result.EmailAddress.Should().Be("ann@example.com");
        result.EmailAddressVerified.Should().BeFalse();
        result.PhoneNumberVerified.Should().BeFalse();
    }

    [Theory]
    [InlineData("preferred_username", "Jane.Doe@example.com")] // not changed yet
    [InlineData("upn", "other")]
    [InlineData("missing", null)]
    [InlineData("", null)] // turned off
    [InlineData(" ", null)]
    [InlineData(null, null)]
    public void ReadPreferredUsername_ConfiguredClaimType_ValueOfThatClaim(string? claimType, string? expected)
    {
        // arrange
        var options = new ExternalIdentityOptions { ProfileClaimTypes = { PreferredUsername = claimType! } };

        // act
        var result = ReadPreferredUsername(options, new Claim("preferred_username", "Jane.Doe@example.com"), new Claim("upn", "other"), new Claim("", "x"));

        // assert
        result.Should().Be(expected);
    }

    [Fact]
    public void ReadPreferredUsername_DefaultOptions_FirstPreferredUsernameClaim()
        => ReadPreferredUsername(new ExternalIdentityOptions(), new Claim("preferred_username", "first"), new Claim("preferred_username", "second")).Should().Be("first");

    // a new value in the profile would save the values of everyone again
    [Fact]
    public void ReadProfile_PreferredUsername_NotPartOfTheProfile()
        => ReadProfile(new ExternalIdentityOptions(), new Claim("preferred_username", "jane.doe")).Hash.Should().Be(Desic.Application.People.IdentityProvider.IdentityProviderProfile.Empty.Hash);

    [Fact]
    public void ReadProfile_IssuedAt_UtcDate()
        => ReadProfile(new ExternalIdentityOptions(), new Claim("iat", "1765400000")).TokenIssuedOn.Should().Be(DateTimeOffset.FromUnixTimeSeconds(1765400000).UtcDateTime);

    [Fact]
    public void ReadProfile_IssuedAtFourMinutesAhead_Kept()
    {
        // arrange
        var seconds = Now.AddMinutes(4).ToUnixTimeSeconds();

        // act
        var result = ReadProfile(new ExternalIdentityOptions(), new Claim("iat", seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        // assert
        result.TokenIssuedOn.Should().Be(Now.AddMinutes(4).UtcDateTime);
    }

    [Fact]
    public void ReadProfile_IssuedAtOneHourAhead_Null()
        => ReadProfile(new ExternalIdentityOptions(), new Claim("iat", Now.AddHours(1).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture))).TokenIssuedOn.Should().BeNull();

    [Theory]
    [InlineData("abc")]
    [InlineData("99999999999999")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("+5")]
    [InlineData(" 5")]
    [InlineData("")]
    public void ReadProfile_InvalidIssuedAt_Null(string value)
    {
        // act
        var act = () => ReadProfile(new ExternalIdentityOptions(), new Claim("iat", value));

        // assert
        act.Should().NotThrow().Which.TokenIssuedOn.Should().BeNull();
    }

    [Fact]
    public void ReadProfile_IssuedAtMissing_Null() => ReadProfile(new ExternalIdentityOptions()).TokenIssuedOn.Should().BeNull();

    private static ExternalIdentity? Read(string subjectClaimType, params Claim[] claims)
        => CreateReader(new ExternalIdentityOptions { SubjectClaimType = subjectClaimType }).Read(new ClaimsPrincipal(new ClaimsIdentity(claims)));

    private static Desic.Application.People.IdentityProvider.IdentityProviderProfile ReadProfile(ExternalIdentityOptions options, params Claim[] claims)
        => CreateReader(options).ReadProfile(new ClaimsPrincipal(new ClaimsIdentity(claims)));

    private static string? ReadPreferredUsername(ExternalIdentityOptions options, params Claim[] claims)
        => CreateReader(options).ReadPreferredUsername(new ClaimsPrincipal(new ClaimsIdentity(claims)));

    private static ExternalIdentityReader CreateReader(ExternalIdentityOptions options) => new(Options.Create(options), new FixedTimeProvider(Now));

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
