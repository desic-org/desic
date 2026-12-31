using AwesomeAssertions;
using Desic.Domain.Common.Entities;

namespace Desic.Infrastructure.Tests.Unit.Data.Configurations;

public class SoftDeleteRelationsTests : ApplicationDbContextImSqliteDependencyTests
{
    // every relation to a parent that can be soft deleted, and whether parent and child are always deleted together
    // when this test fails because of a new relation, add it here with the reason. Only say "together" when every use case that deletes the parent also deletes the child, in the same save
    // "not together" means that a child can have a deleted parent, so:
    // - a query that reads the parent through a navigation property (x.User!.Username, Include) has to check the DeletedOn of the parent itself, because WhereNotDeleted is only for the table that the query names
    // - a query that reads only the children has to check the parent too
    // a query that decides access always checks every table, also when they are deleted together
    private static readonly Dictionary<string, string> _relations = new()
    {
        ["User.PersonId -> Person"] = "together: DeleteUser deletes both, and DeletePerson refuses a person who has a user",
        ["EmailAddress.PersonId -> Person"] = "not together: stays as it is when its person is deleted, and can be removed earlier",
        ["PhoneNumber.PersonId -> Person"] = "not together: stays as it is when its person is deleted, and can be removed earlier",
        ["UserIdentity.UserId -> User"] = "not together: has no soft delete: the login of a deleted user stays, so that they can't register again",
        ["UserAppearance.UserId -> User"] = "not together: has no soft delete",
        ["UserListPreference.UserId -> User"] = "not together: has no soft delete",
        ["UserPermission.UserId -> User"] = "not together: stays when its user is deleted, and can be taken away earlier",
        ["UserRole.UserId -> User"] = "not together: stays when its user is deleted, and can be taken away earlier",
        ["UserRole.RoleId -> Role"] = "not together: can be taken away earlier, and stays when its role is deleted, which is possible when only deleted users have it",
        ["RolePermission.RoleId -> Role"] = "not together: stays when its role is deleted, and can be taken away earlier",
        ["IanaTimeZone.CountryId -> Iso3166Country"] = "not together: the seeding deletes them separately",
    };

    [Fact]
    public void Model_RelationsToParentsWithSoftDelete_AllHaveAnAnswerToDeletedTogether()
    {
        var relations =
            from entityType in DbContext.Model.GetEntityTypes()
            from foreignKey in entityType.GetDeclaredForeignKeys()
            where foreignKey.PrincipalEntityType.ClrType.IsAssignableTo(typeof(SoftDeletableEntity))
            select $"{entityType.ClrType.Name}.{string.Join('+', foreignKey.Properties.Select(x => x.Name))} -> {foreignKey.PrincipalEntityType.ClrType.Name}";

        relations.Should().BeEquivalentTo(_relations.Keys, because: "each relation needs an answer to whether both are always deleted together; if not, a query that reads the parent through a navigation property needs its own DeletedOn == null, and one that reads only the children has to check the parent too");
    }
}
