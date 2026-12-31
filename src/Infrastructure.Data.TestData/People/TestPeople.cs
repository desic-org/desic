using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EmailAddresses;
using Desic.Domain.Labels;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Shared.Extensions;

namespace Desic.Infrastructure.Data.TestData.People;

public static class TestPeople
{
    private static readonly Guid GuidTemplate = Person.ClassEntityType.Id.ToTestData();
    private static readonly Guid EmailAddressGuidTemplate = EmailAddress.ClassEntityType.Id.ToTestData();
    private static readonly Guid PhoneNumberGuidTemplate = PhoneNumber.ClassEntityType.Id.ToTestData();
    private static readonly DateTime DefaultOn = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    // the contacts have no user: their sequential ids start far above any realistic number of test users, so the person of a user and a contact never share an id
    public const int FirstContactSequentialId = 1_000_000_001;
    public const int ContactCount = 3;

    public static IReadOnlyList<Guid> ContactIds { get; } = Enumerable.Range(FirstContactSequentialId, ContactCount).Select(x => GuidTemplate.ToIntBasedGuid(x)).ToList();

    public static Guid GetId(int sequentialId) => GuidTemplate.ToIntBasedGuid(sequentialId);
    public static Guid GetEmailAddressId(int sequentialId) => EmailAddressGuidTemplate.ToIntBasedGuid(sequentialId);
    public static Guid GetPhoneNumberId(int sequentialId) => PhoneNumberGuidTemplate.ToIntBasedGuid(sequentialId);

    // the person of a test user: the same sequential id, audit values and deleted state as the user
    public static Person ForUser(User user, int sequentialId, string namePrefix)
    {
        var givenName = namePrefix;
        var familyName = $"User {sequentialId}";
        var person = new Person
        {
            Id = user.PersonId,
            GivenName = givenName,
            FamilyName = familyName,
            DisplayName = $"{givenName} {familyName}",
        };
        CopyCreatedAndModified(user, person);
        person.DeletedOn = user.DeletedOn;
        person.DeletedById = user.DeletedById;
        person.DeletedByName = user.DeletedByName;
        person.DeletedByTypeId = user.DeletedByTypeId;
        return person;
    }

    // people without a user: Contacts returns them in the order of their sequential ids
    public static IEnumerable<Person> Contacts(IReadOnlyMinimalEntity? by = null)
    {
        by ??= SystemLabels.System;
        var namedBy = by as IReadOnlyNameable;
        for (var sequentialId = FirstContactSequentialId; sequentialId < FirstContactSequentialId + ContactCount; ++sequentialId)
        {
            yield return new Person
            {
                Id = GetId(sequentialId),
                CreatedOn = DefaultOn,
                CreatedById = by.Id,
                CreatedByName = namedBy?.Name,
                CreatedByTypeId = by.SystemEntityType.Id,
                ModifiedOn = DefaultOn,
                ModifiedById = by.Id,
                ModifiedByName = namedBy?.Name,
                ModifiedByTypeId = by.SystemEntityType.Id,
                GivenName = "Contact",
                FamilyName = $"Person {sequentialId}",
                DisplayName = $"Contact Person {sequentialId}",
            };
        }
    }

    // the predefined users and the contacts have one primary email address (unverified, entered by a user), persons 1 and 4 also a phone number
    // each row was created and modified when its person was; it isn't deleted, also not when its person is, as in the application
    public static IEnumerable<EmailAddress> EmailAddresses(Person person, int sequentialId)
    {
        if (!HasContactDetails(sequentialId)) yield break;
        var emailAddress = new EmailAddress
        {
            Id = GetEmailAddressId(sequentialId),
            PersonId = person.Id,
            Address = sequentialId >= FirstContactSequentialId ? $"contact-{sequentialId}@desic.test" : $"predefined-{sequentialId}@desic.test",
            IsPrimary = true,
            IsVerified = false,
            Source = ValueSource.User,
        };
        CopyCreatedAndModified(person, emailAddress);
        yield return emailAddress;
    }

    public static IEnumerable<PhoneNumber> PhoneNumbers(Person person, int sequentialId)
    {
        if (sequentialId is not (1 or 4)) yield break;
        var phoneNumber = new PhoneNumber
        {
            Id = GetPhoneNumberId(sequentialId),
            PersonId = person.Id,
            Number = $"+1555010000{sequentialId}",
            IsPrimary = true,
            IsVerified = false,
            Source = ValueSource.User,
        };
        CopyCreatedAndModified(person, phoneNumber);
        yield return phoneNumber;
    }

    private static bool HasContactDetails(int sequentialId) => sequentialId is >= 1 and <= TestUsers.PredefinedCount or >= FirstContactSequentialId;

    private static void CopyCreatedAndModified(ModifiableEntity from, ModifiableEntity to)
    {
        to.CreatedOn = from.CreatedOn;
        to.CreatedById = from.CreatedById;
        to.CreatedByName = from.CreatedByName;
        to.CreatedByTypeId = from.CreatedByTypeId;
        to.ModifiedOn = from.ModifiedOn;
        to.ModifiedById = from.ModifiedById;
        to.ModifiedByName = from.ModifiedByName;
        to.ModifiedByTypeId = from.ModifiedByTypeId;
    }
}
