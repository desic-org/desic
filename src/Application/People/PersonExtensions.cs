using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;

namespace Desic.Application.People;

public static class PersonExtensions
{
    // a list that is null stays null (the caller may not see it); rows are ordered primary first, then by value
    public static PersonModel ToModel(this Person person, Guid? userId, IEnumerable<EmailAddress>? emailAddresses, IEnumerable<PhoneNumber>? phoneNumbers)
    {
        return new PersonModel(person)
        {
            DisplayName = person.DisplayName,
            DisplayNameSource = person.DisplayNameSource,
            GivenName = person.GivenName,
            GivenNameSource = person.GivenNameSource,
            FamilyName = person.FamilyName,
            FamilyNameSource = person.FamilyNameSource,
            Locale = person.Locale,
            LocaleSource = person.LocaleSource,
            TimeZone = person.TimeZone,
            TimeZoneSource = person.TimeZoneSource,
            UserId = userId,
            EmailAddresses = emailAddresses?.OrderByDescending(x => x.IsPrimary).ThenBy(x => x.Address, StringComparer.Ordinal).Select(x => new EmailAddressModel(x) { Address = x.Address, IsPrimary = x.IsPrimary, IsVerified = x.IsVerified, Source = x.Source }).ToList(),
            PhoneNumbers = phoneNumbers?.OrderByDescending(x => x.IsPrimary).ThenBy(x => x.Number, StringComparer.Ordinal).Select(x => new PhoneNumberModel(x) { Number = x.Number, IsPrimary = x.IsPrimary, IsVerified = x.IsVerified, Source = x.Source }).ToList(),
            Version = person.Version,
        };
    }
}
