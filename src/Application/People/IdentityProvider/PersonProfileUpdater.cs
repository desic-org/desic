using Desic.Application.Common.Interfaces;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;

namespace Desic.Application.People.IdentityProvider;

// applies the values an identity provider sent to a person and its email addresses and phone numbers
internal static class PersonProfileUpdater
{
    // a value that is present is set and comes from the identity provider from now on; a value of the identity provider that is missing is kept and becomes the user's
    // a person has at most one email address and one phone number of the identity provider (the token carries one of each); a changed one is removed and a new one added
    // email addresses and phone numbers are changed in place in the lists (added at the end, removed taken out) and added or removed through the db context (Remove soft deletes);
    // the lists must hold only rows that aren't deleted; for an existing person, the person and all those rows must be loaded tracked (AsTracking) and saved together,
    // or changes to untracked rows (a released row's unverified flag) are lost
    // returns whether anything changed; the person's version also covers its rows, so an existing person gets a new version to be saved with them (checked by AuditingInterceptor)
    internal static bool Apply(this IApplicationDbContext dbContext, Person person, IList<EmailAddress> emailAddresses, IList<PhoneNumber> phoneNumbers, IdentityProviderProfile profile, bool isNew)
    {
        var changed = false;
        changed |= Resolve(profile.DisplayName, person.DisplayName, person.DisplayNameSource, (v, s) => { person.DisplayName = v; person.DisplayNameSource = s; });
        changed |= Resolve(profile.GivenName, person.GivenName, person.GivenNameSource, (v, s) => { person.GivenName = v; person.GivenNameSource = s; });
        changed |= Resolve(profile.FamilyName, person.FamilyName, person.FamilyNameSource, (v, s) => { person.FamilyName = v; person.FamilyNameSource = s; });
        changed |= Resolve(profile.Locale, person.Locale, person.LocaleSource, (v, s) => { person.Locale = v; person.LocaleSource = s; });
        changed |= Resolve(profile.TimeZone, person.TimeZone, person.TimeZoneSource, (v, s) => { person.TimeZone = v; person.TimeZoneSource = s; });
        changed |= ApplyEmailAddress(dbContext, person, emailAddresses, profile);
        changed |= ApplyPhoneNumber(dbContext, person, phoneNumbers, profile);

        if (changed && !isNew) person.Version = Guid.NewGuid();
        return changed;
    }

    private static bool Resolve(string? profileValue, string? value, ValueSource source, Action<string?, ValueSource> set)
    {
        if (profileValue is not null)
        {
            if (string.Equals(profileValue, value, StringComparison.Ordinal) && source == ValueSource.IdentityProvider) return false;
            set(profileValue, ValueSource.IdentityProvider);
            return true;
        }

        if (source != ValueSource.IdentityProvider) return false;
        set(value, ValueSource.User);
        return true;
    }

    private static bool ApplyEmailAddress(IApplicationDbContext dbContext, Person person, IList<EmailAddress> rows, IdentityProviderProfile profile)
    {
        var changed = false;
        var current = rows.FirstOrDefault(x => x.Source == ValueSource.IdentityProvider);

        if (profile.EmailAddress is null)
        {
            if (current is null) return false;
            // only a token vouches for the address
            current.Source = ValueSource.User;
            current.IsVerified = false;
            return true;
        }

        var provider = rows.FirstOrDefault(x => string.Equals(x.Address, profile.EmailAddress, StringComparison.OrdinalIgnoreCase));
        if (current is not null && current != provider)
        {
            dbContext.EmailAddresses.Remove(current);
            rows.Remove(current);
            changed = true;
        }

        if (provider is null)
        {
            provider = new EmailAddress { Id = dbContext.CreateSequentialGuid(), PersonId = person.Id, Address = profile.EmailAddress };
            dbContext.EmailAddresses.Add(provider);
            rows.Add(provider);
            changed = true;
        }

        if (provider.Address != profile.EmailAddress || provider.IsVerified != profile.EmailAddressVerified || provider.Source != ValueSource.IdentityProvider)
        {
            provider.Address = profile.EmailAddress;
            provider.IsVerified = profile.EmailAddressVerified;
            provider.Source = ValueSource.IdentityProvider;
            changed = true;
        }

        if (!rows.Any(x => x.IsPrimary))
        {
            provider.IsPrimary = true;
            changed = true;
        }

        return changed;
    }

    private static bool ApplyPhoneNumber(IApplicationDbContext dbContext, Person person, IList<PhoneNumber> rows, IdentityProviderProfile profile)
    {
        var changed = false;
        var current = rows.FirstOrDefault(x => x.Source == ValueSource.IdentityProvider);

        if (profile.PhoneNumber is null)
        {
            if (current is null) return false;
            // only a token vouches for the number
            current.Source = ValueSource.User;
            current.IsVerified = false;
            return true;
        }

        var provider = rows.FirstOrDefault(x => string.Equals(x.Number, profile.PhoneNumber, StringComparison.Ordinal));
        if (current is not null && current != provider)
        {
            dbContext.PhoneNumbers.Remove(current);
            rows.Remove(current);
            changed = true;
        }

        if (provider is null)
        {
            provider = new PhoneNumber { Id = dbContext.CreateSequentialGuid(), PersonId = person.Id, Number = profile.PhoneNumber };
            dbContext.PhoneNumbers.Add(provider);
            rows.Add(provider);
            changed = true;
        }

        if (provider.IsVerified != profile.PhoneNumberVerified || provider.Source != ValueSource.IdentityProvider)
        {
            provider.IsVerified = profile.PhoneNumberVerified;
            provider.Source = ValueSource.IdentityProvider;
            changed = true;
        }

        if (!rows.Any(x => x.IsPrimary))
        {
            provider.IsPrimary = true;
            changed = true;
        }

        return changed;
    }
}
