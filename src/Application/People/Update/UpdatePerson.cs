using System.Globalization;
using System.Text;

namespace Desic.Application.People.Update;

// replaces all of these values (null clears one, except the display name, which is required); the contact details have their own endpoints, and the sources of the values can't be changed
public sealed record UpdatePerson
{
    public required string DisplayName { get; init; }
    public string? GivenName { get; init; }
    public string? FamilyName { get; init; }
    public string? Locale { get; init; }
    public string? TimeZone { get; init; }

    // the generated ToString with the values reduced to set or not set: they are personal data and the request is logged
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"DisplayName = {SetOrNot(DisplayName)}, GivenName = {SetOrNot(GivenName)}, FamilyName = {SetOrNot(FamilyName)}, Locale = {SetOrNot(Locale)}, TimeZone = {SetOrNot(TimeZone)}");
        return true;
    }

    private static string SetOrNot(string? value) => value is null ? "not set" : "set";
}
