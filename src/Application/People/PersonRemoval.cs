using Desic.Application.Common.Interfaces;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;

namespace Desic.Application.People;

internal static class PersonRemoval
{
    // the person's email addresses and phone numbers are removed together with the person, so that they are saved with a change to the person (see AuditingInterceptor in Infrastructure)
    public static void RemovePerson(this IApplicationDbContext dbContext, Person person, IEnumerable<EmailAddress> emailAddresses, IEnumerable<PhoneNumber> phoneNumbers)
    {
        foreach (var emailAddress in emailAddresses) dbContext.EmailAddresses.Remove(emailAddress);
        foreach (var phoneNumber in phoneNumbers) dbContext.PhoneNumbers.Remove(phoneNumber);
        dbContext.People.Remove(person);
    }
}
