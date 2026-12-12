using System.Globalization;
using System.Text;

namespace Desic.Application.People.UpdateContactDetails;

// replaces all email addresses and phone numbers of a person; the ones that come from the identity provider must be in the lists
public sealed record UpdateContactDetails
{
    public required IReadOnlyList<UpdateEmailAddress> EmailAddresses { get; init; }
    public required IReadOnlyList<UpdatePhoneNumber> PhoneNumbers { get; init; }

    // the generated ToString with the items reduced to counts: they are personal data and the request is logged
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"EmailAddresses = {EmailAddresses.Count}, PhoneNumbers = {PhoneNumbers.Count}");
        return true;
    }
}
