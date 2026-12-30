using Desic.Domain.Users;
using System.Globalization;
using System.Text;

namespace Desic.Application.Users.SuggestUsername;

// makes a username from a value of an access token, which can have any character; every result passes UsernameRules.ValidUsername
internal static class UsernameSuggestion
{
    private const int MaxLengthValue = 256;

    // null when no good username can be made from the value; never throws
    internal static string? Create(string? value)
    {
        // guests of Entra can have a name like jane_contoso.com#EXT#@... or jane_contoso.com_EXT_@..., which contains their complete email address
        if (value is null || value.Length > MaxLengthValue || value.Contains('#', StringComparison.Ordinal) || value.Contains("_EXT_@", StringComparison.OrdinalIgnoreCase)) return null;

        // also nothing is left of a phone number (+31612345678)
        var end = value.IndexOfAny(['@', '+']);
        if (SeparateAccents(end < 0 ? value : value[..end]) is not { } text) return null;

        var builder = new StringBuilder(text.Length);
        foreach (var character in text.ToLowerInvariant())
        {
            if (char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character)) builder.Append(character);
            else if (character is '.' or '_' or '-' || char.IsWhiteSpace(character))
            {
                // not at the start, and only the first one in a row
                if (builder.Length > 0 && char.IsAsciiLetterOrDigit(builder[^1])) builder.Append(char.IsWhiteSpace(character) ? '.' : character);
            }
            else if (IsNeeded(character)) return null;
        }

        var result = builder.ToString().TrimEnd('.', '_', '-');
        return result.Length is >= User.MinLengthUsername and <= User.MaxLengthUsername && result.Any(char.IsAsciiLetterLower) ? result : null;
    }

    // a letter, digit or emoji that a username can't have: without it the name would be mangled, and then no suggestion is better; anything else (e.g. an accent or an apostrophe) can be left out
    private static bool IsNeeded(char character)
        => char.IsLetterOrDigit(character) || char.IsSurrogate(character) || char.GetUnicodeCategory(character) == UnicodeCategory.OtherSymbol;

    // é becomes e with a separate accent; null for a text that isn't valid Unicode, e.g. with U+FFFE or half of a surrogate pair
    private static string? SeparateAccents(string text)
    {
        try
        {
            return text.Normalize(NormalizationForm.FormD);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
