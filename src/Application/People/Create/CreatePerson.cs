using System.Globalization;
using System.Text;

namespace Desic.Application.People.Create;

// a person without a user (a contact); the values are the ones a user can enter, so their source is always the user
public sealed record CreatePerson
{
    /// <summary>The complete name, as you want to show it. It can't start or end with a space, and can't contain line breaks and most invisible characters.</summary>
    /// <example>Jane Doe</example>
    public required string DisplayName { get; init; }
    /// <summary>The first name. The rules are the same as for <c>displayName</c>.</summary>
    /// <example>Jane</example>
    public string? GivenName { get; init; }
    /// <summary>The last name. The rules are the same as for <c>displayName</c>.</summary>
    /// <example>Doe</example>
    public string? FamilyName { get; init; }
    /// <summary>The language and region that the person wants, e.g. for how a site shows dates. See <c>GET /v1/cldr-locales</c>.</summary>
    /// <example>nl-NL</example>
    public string? Locale { get; init; }
    /// <summary>The time zone of the person, see <c>GET /v1/iana-time-zones</c>.</summary>
    /// <example>Europe/Amsterdam</example>
    public string? TimeZone { get; init; }

    // the generated ToString with the values reduced to set or not set: they are personal data and the request is logged
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"DisplayName = {SetOrNot(DisplayName)}, GivenName = {SetOrNot(GivenName)}, FamilyName = {SetOrNot(FamilyName)}, Locale = {SetOrNot(Locale)}, TimeZone = {SetOrNot(TimeZone)}");
        return true;
    }

    private static string SetOrNot(string? value) => value is null ? "not set" : "set";
}
