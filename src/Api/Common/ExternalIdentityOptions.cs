namespace Desic.Api.Common;

// bound from the "Authentication" configuration section
internal sealed class ExternalIdentityOptions
{
    public const string SectionName = "Authentication";

    // the access token claim holding the identity provider's permanent id for the login ("oid" is recommended for Entra, whose "sub" differs per app registration);
    // don't change this once users are registered, otherwise their logins no longer match
    public string SubjectClaimType { get; set; } = "sub";

    public ProfileClaimTypeOptions ProfileClaimTypes { get; set; } = new();
}

// the access token claims holding the values about the person; an empty value turns that claim off
internal sealed class ProfileClaimTypeOptions
{
    public string DisplayName { get; set; } = "name";
    public string GivenName { get; set; } = "given_name";
    public string FamilyName { get; set; } = "family_name";
    public string Locale { get; set; } = "locale";
    public string TimeZone { get; set; } = "zoneinfo";
    public string Email { get; set; } = "email";

    // only map the verified claims to a claim meaning the user proved control of that exact address
    public string EmailVerified { get; set; } = "email_verified";
    public string PhoneNumber { get; set; } = "phone_number";
    public string PhoneNumberVerified { get; set; } = "phone_number_verified";

    // only to suggest a username to someone who registers: never saved, and never used to find a login or user
    public string PreferredUsername { get; set; } = "preferred_username";
}
