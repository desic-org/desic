using Desic.Application.People.IdentityProvider;
using Desic.Application.Users;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Security.Claims;

namespace Desic.Api.Common;

public interface IExternalIdentityReader
{
    // null when the access token doesn't identify a login (the subject claim is missing)
    ExternalIdentity? Read(ClaimsPrincipal principal);

    // the values the access token carries about the person; never throws on a claim value, what can't be used is dropped
    IdentityProviderProfile ReadProfile(ClaimsPrincipal principal);

    // the name of the login at the identity provider, as it is in the token; only to suggest a username from
    // not a part of the profile, because it is never saved: the hash of the profile decides when its values are saved again
    string? ReadPreferredUsername(ClaimsPrincipal principal);
}

internal sealed class ExternalIdentityReader(IOptions<ExternalIdentityOptions> options, TimeProvider timeProvider) : IExternalIdentityReader
{
    private const string IssuerClaimType = "iss";
    private const string IssuedAtClaimType = "iat";

    // allowed difference between the identity provider's clock and ours
    private static readonly TimeSpan IssuedAtTolerance = TimeSpan.FromMinutes(5);

    private readonly ExternalIdentityOptions _options = options.Value;
    private readonly TimeProvider _timeProvider = timeProvider;

    public ExternalIdentity? Read(ClaimsPrincipal principal)
    {
        var issuer = principal.FindFirstValue(IssuerClaimType);
        var subject = principal.FindFirstValue(_options.SubjectClaimType);
        return string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(subject) ? null : new ExternalIdentity(Issuer: issuer, Subject: subject);
    }

    public IdentityProviderProfile ReadProfile(ClaimsPrincipal principal)
    {
        var types = _options.ProfileClaimTypes;
        return IdentityProviderProfile.Create(
            displayName: Value(principal, types.DisplayName),
            givenName: Value(principal, types.GivenName),
            familyName: Value(principal, types.FamilyName),
            locale: Value(principal, types.Locale),
            timeZone: Value(principal, types.TimeZone),
            emailAddress: Value(principal, types.Email),
            emailAddressVerified: Verified(principal, types.Email, types.EmailVerified),
            phoneNumber: Value(principal, types.PhoneNumber),
            phoneNumberVerified: Verified(principal, types.PhoneNumber, types.PhoneNumberVerified),
            tokenIssuedOn: ReadIssuedAt(principal));
    }

    public string? ReadPreferredUsername(ClaimsPrincipal principal) => Value(principal, _options.ProfileClaimTypes.PreferredUsername);

    private static string? Value(ClaimsPrincipal principal, string claimType) => string.IsNullOrWhiteSpace(claimType) ? null : principal.FindFirstValue(claimType);

    // with more than one value for the claim or for its verified claim it is unclear which one was verified, so the first value is kept, unverified
    // a missing or blank claim type (the claim is turned off) is never verified
    private static bool Verified(ClaimsPrincipal principal, string valueClaimType, string verifiedClaimType)
        => !string.IsNullOrWhiteSpace(valueClaimType) && !string.IsNullOrWhiteSpace(verifiedClaimType)
            && principal.FindAll(valueClaimType).Take(2).Count() == 1
            && principal.FindAll(verifiedClaimType).Take(2).Count() == 1
            && bool.TryParse(Value(principal, verifiedClaimType), out var verified) && verified;

    // only a plain integer within [Unix 0, now + tolerance] counts: anything else would make the conversion throw, or freeze the refreshes (an issue time in the future)
    private DateTime? ReadIssuedAt(ClaimsPrincipal principal)
    {
        if (!long.TryParse(principal.FindFirstValue(IssuedAtClaimType), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            || seconds > (_timeProvider.GetUtcNow() + IssuedAtTolerance).ToUnixTimeSeconds())
        {
            return null;
        }

        return DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime;
    }
}
