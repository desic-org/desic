using System.Globalization;
using System.Text;

namespace Desic.Application.People.UpdateContactDetails;

// the source and the verified flag of a number can't be set: a new number is the user's own and unverified
public sealed record UpdatePhoneNumber
{
    /// <summary>The complete number: a <c>+</c>, the country code and the rest of the number, with only digits. So no spaces, and no <c>0</c> after the <c>+</c>.</summary>
    /// <example>+442079460958</example>
    public required string Number { get; init; }
    /// <summary>Whether this is the number that the person prefers. Without it, the value is <c>false</c>.</summary>
    public bool IsPrimary { get; init; }

    // the generated ToString without the number: it is personal data and the request is logged
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"IsPrimary = {IsPrimary}");
        return true;
    }
}
