using System.Globalization;
using System.Text;

namespace Desic.Application.People.UpdateContactDetails;

// the source and the verified flag of an address can't be set: a new address is the user's own and unverified
public sealed record UpdateEmailAddress
{
    public required string Address { get; init; }
    public bool IsPrimary { get; init; }

    // the generated ToString without the address: it is personal data and the request is logged
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"IsPrimary = {IsPrimary}");
        return true;
    }
}
