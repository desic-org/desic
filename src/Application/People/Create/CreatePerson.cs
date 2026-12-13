using System.Globalization;
using System.Text;

namespace Desic.Application.People.Create;

// a person without a user (a contact); the values are the ones a user can enter, so their source is always the user
public sealed record CreatePerson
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
