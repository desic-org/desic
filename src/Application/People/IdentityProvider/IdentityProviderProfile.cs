using Desic.Domain.People;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DomainEmailAddress = Desic.Domain.EmailAddresses.EmailAddress;
using DomainPhoneNumber = Desic.Domain.PhoneNumbers.PhoneNumber;

namespace Desic.Application.People.IdentityProvider;

// the values a login's access token carries about the person, normalized; null: not sent (or invalid, then dropped)
public sealed class IdentityProviderProfile
{
    // part of the hash: change it when the normalization rules change, to apply the profile again
    private const string HashFormat = "v1";

    // the patterns match in linear time and the length is checked first, so this is only a safeguard
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex NameRegex = new(Person.RegexName, RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex LocaleRegex = new(Person.RegexLocale, RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex TimeZoneRegex = new(Person.RegexTimeZone, RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex EmailAddressRegex = new(DomainEmailAddress.RegexAddress, RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex PhoneNumberRegex = new(DomainPhoneNumber.RegexNumber, RegexOptions.CultureInvariant, MatchTimeout);

    private IdentityProviderProfile(string? displayName, string? givenName, string? familyName, string? locale, string? timeZone,
        string? emailAddress, bool emailAddressVerified, string? phoneNumber, bool phoneNumberVerified, DateTime? tokenIssuedOn)
    {
        DisplayName = displayName;
        GivenName = givenName;
        FamilyName = familyName;
        Locale = locale;
        TimeZone = timeZone;
        EmailAddress = emailAddress;
        EmailAddressVerified = emailAddressVerified;
        PhoneNumber = phoneNumber;
        PhoneNumberVerified = phoneNumberVerified;
        TokenIssuedOn = tokenIssuedOn;
        Hash = ComputeHash();
    }

    public static IdentityProviderProfile Empty { get; } = Create(null, null, null, null, null, null, false, null, false, null);

    public string? DisplayName { get; }
    public string? GivenName { get; }
    public string? FamilyName { get; }
    public string? Locale { get; }
    public string? TimeZone { get; }
    public string? EmailAddress { get; }
    public bool EmailAddressVerified { get; }
    public string? PhoneNumber { get; }
    public bool PhoneNumberVerified { get; }

    // the token's "iat" (UTC); not part of Hash
    public DateTime? TokenIssuedOn { get; }

    // base64 SHA-256 of the format and the values, each length-prefixed
    public string Hash { get; }

    // the only factory: trims, drops empty and invalid values, turns "_" in a locale into "-", removes spaces, '-', '(', ')' and '.' from a phone number;
    // a phone number with "(0)" is dropped: without the parentheses it is a different number, and whether the 0 belongs to it differs by country (+44 (0)20 7946 0958)
    // a verified flag without its value is false
    public static IdentityProviderProfile Create(string? displayName, string? givenName, string? familyName, string? locale, string? timeZone,
        string? emailAddress, bool emailAddressVerified, string? phoneNumber, bool phoneNumberVerified, DateTime? tokenIssuedOn)
    {
        var email = Normalize(emailAddress, DomainEmailAddress.MaxLengthAddress, EmailAddressRegex);
        var withoutSpaces = phoneNumber?.Replace(" ", "", StringComparison.Ordinal);
        var phone = withoutSpaces is not null && withoutSpaces.Contains("(0)", StringComparison.Ordinal)
            ? null
            : Normalize(withoutSpaces?.Replace("-", "", StringComparison.Ordinal).Replace("(", "", StringComparison.Ordinal)
                .Replace(")", "", StringComparison.Ordinal).Replace(".", "", StringComparison.Ordinal), DomainPhoneNumber.MaxLengthNumber, PhoneNumberRegex);
        return new IdentityProviderProfile(
            Normalize(displayName, Person.MaxLengthDisplayName, NameRegex),
            Normalize(givenName, Person.MaxLengthGivenName, NameRegex),
            Normalize(familyName, Person.MaxLengthFamilyName, NameRegex),
            Normalize(locale?.Replace('_', '-'), Person.MaxLengthLocale, LocaleRegex),
            Normalize(timeZone, Person.MaxLengthTimeZone, TimeZoneRegex),
            email,
            email is not null && emailAddressVerified,
            phone,
            phone is not null && phoneNumberVerified,
            tokenIssuedOn);
    }

    // false when the hash is the one applied last; otherwise only a token issued later than the one applied last (any issue time wins over none stored)
    // two tokens of one login with different values must not replace each other on every request: only a strictly later one counts
    // a token without an issue time replaces only when the login never applied a profile: otherwise two such tokens with different values would rewrite the person
    // on every request (RFC 9068 requires "iat" in JWT access tokens)
    // a login that never applied a profile and sends no values has nothing to apply, and must not release the values another login of the same user set
    public bool ShouldReplace(string? appliedHash, DateTime? appliedTokenIssuedOn)
    {
        if (string.Equals(Hash, appliedHash, StringComparison.Ordinal))
        {
            return false;
        }

        if (appliedHash is null && string.Equals(Hash, Empty.Hash, StringComparison.Ordinal))
        {
            return false;
        }

        if (TokenIssuedOn is null)
        {
            return appliedHash is null;
        }

        return appliedTokenIssuedOn is null || TokenIssuedOn > appliedTokenIssuedOn;
    }

    // which values are set, never the values themselves (personal data must not reach the logs)
    public override string ToString() =>
        $"DisplayName: {Set(DisplayName)}, GivenName: {Set(GivenName)}, FamilyName: {Set(FamilyName)}, Locale: {Set(Locale)}, TimeZone: {Set(TimeZone)}, "
        + $"EmailAddress: {Set(EmailAddress)}, EmailAddressVerified: {EmailAddressVerified}, PhoneNumber: {Set(PhoneNumber)}, PhoneNumberVerified: {PhoneNumberVerified}, "
        + $"TokenIssuedOn: {Set(TokenIssuedOn)}";

    private static string Set(object? value) => value is null ? "not set" : "set";

    private static string? Normalize(string? value, int maxLength, Regex regex)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > maxLength) return null;
        try
        {
            return regex.IsMatch(trimmed) ? trimmed : null;
        }
        catch (RegexMatchTimeoutException)
        {
            // a value that can't be checked in time counts as invalid, so reading a token never throws
            return null;
        }
    }

    private string ComputeHash()
    {
        var builder = new StringBuilder(HashFormat);
        Append(builder, DisplayName);
        Append(builder, GivenName);
        Append(builder, FamilyName);
        Append(builder, Locale);
        Append(builder, TimeZone);
        Append(builder, EmailAddress);
        Append(builder, EmailAddressVerified ? "1" : "0");
        Append(builder, PhoneNumber);
        Append(builder, PhoneNumberVerified ? "1" : "0");
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));

        // "-1:" for null, so that null and an empty value can't give the same text
        static void Append(StringBuilder builder, string? value)
            => builder.Append(CultureInfo.InvariantCulture, $"|{value?.Length ?? -1}:{value}");
    }
}
