using System.Globalization;
using System.Text;

namespace Desic.Application.People.UpdateContactDetails;

// the source and the verified flag of a number can't be set: a new number is the user's own and unverified
public sealed record UpdatePhoneNumber
{
    public required string Number { get; init; }
    public bool IsPrimary { get; init; }

    // the generated ToString without the number: it is personal data and the request is logged
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"IsPrimary = {IsPrimary}");
        return true;
    }
}
