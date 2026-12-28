using System.Globalization;
using System.Text;

namespace Desic.Application.Users.Register;

// what callers may choose when registering themselves; kept separate from CreateUser so properties added there later (e.g. permissions) can't be self-assigned
public sealed record RegisterUser
{
    /// <summary>Letters (<c>a</c> to <c>z</c>) and digits, with a single <c>.</c>, <c>_</c> or <c>-</c> between them. No two users can have the same username, and capitals don't make a difference: <c>Jane.Doe</c> and <c>jane.doe</c> are the same.</summary>
    /// <example>jane.doe</example>
    public required string Username { get; init; }
    /// <summary>The language and region that you want, e.g. for how a site shows dates. Only used if your access token has no valid locale.</summary>
    /// <example>nl-NL</example>
    // the values of the browser, used where the login has none; an invalid one is ignored, because it must not stop anyone from registering
    public string? Locale { get; init; }
    /// <summary>Your time zone, as a name of the IANA list. Only used if your access token has no valid time zone.</summary>
    /// <example>Europe/Amsterdam</example>
    public string? TimeZone { get; init; }

    // the generated ToString with the locale and time zone reduced to set or not set: they are personal data and the request is logged
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"Username = {Username}, Locale = {SetOrNot(Locale)}, TimeZone = {SetOrNot(TimeZone)}");
        return true;
    }

    private static string SetOrNot(string? value) => value is null ? "not set" : "set";
}
