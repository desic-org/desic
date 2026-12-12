using Desic.Domain.People;
using Desic.Domain.Users;
using Desic.Shared.Extensions;

namespace Desic.Infrastructure.Data.TestData.People;

public static class TestPeople
{
    private static readonly Guid GuidTemplate = Person.ClassEntityType.Id.ToTestData();

    public static Guid GetId(int sequentialId) => GuidTemplate.ToIntBasedGuid(sequentialId);

    // the person of a test user: the same sequential id, audit values and deleted state as the user
    public static Person ForUser(User user, int sequentialId, string namePrefix)
    {
        var givenName = namePrefix;
        var familyName = $"User {sequentialId}";
        return new Person
        {
            Id = user.PersonId,
            CreatedOn = user.CreatedOn,
            CreatedById = user.CreatedById,
            CreatedByName = user.CreatedByName,
            CreatedByTypeId = user.CreatedByTypeId,
            ModifiedOn = user.ModifiedOn,
            ModifiedById = user.ModifiedById,
            ModifiedByName = user.ModifiedByName,
            ModifiedByTypeId = user.ModifiedByTypeId,
            DeletedOn = user.DeletedOn,
            DeletedById = user.DeletedById,
            DeletedByName = user.DeletedByName,
            DeletedByTypeId = user.DeletedByTypeId,
            GivenName = givenName,
            FamilyName = familyName,
            DisplayName = $"{givenName} {familyName}",
        };
    }
}
