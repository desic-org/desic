using System.Globalization;
using System.Text;

namespace Desic.Application.Users.Register;

// what callers may choose when registering themselves; kept separate from CreateUser so properties added there later (e.g. permissions) can't be self-assigned
public sealed record RegisterUser
{
    public required string Username { get; init; }
    // the values of the browser, used where the login has none; an invalid one is ignored, because it must not stop anyone from registering
    public string? Locale { get; init; }
    public string? TimeZone { get; init; }

    // the generated ToString with the locale and time zone reduced to set or not set: they are personal data and the request is logged
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"Username = {Username}, Locale = {SetOrNot(Locale)}, TimeZone = {SetOrNot(TimeZone)}");
        return true;
    }

    private static string SetOrNot(string? value) => value is null ? "not set" : "set";
}
