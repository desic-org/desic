using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common.Models;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Desic.Application.Tests.Unit.Authorization;

// what is found is tested with a database (DeletedItemsTests of the integration tests)
public class DeletedItemsQueriesTests
{
    private readonly FakeLogger<DeletedItemsQueriesTests> _logger = new();
    private readonly IQueryable<Role> _roles = new List<Role>().AsQueryable();

    [Fact]
    public void WithDeleted_Exclude_OnlyNotDeletedWithoutPermissionAndNothingLogged()
    {
        var present = new Role { Id = 1.ToGuid(), Name = "present" };
        var roles = new List<Role> { present, new() { Id = 2.ToGuid(), Name = "deleted", DeletedOn = DateTime.UnixEpoch } }.AsQueryable();

        var result = roles.WithDeleted(DeletedItems.Exclude, NewUser(), Permissions.Roles.ReadDeleted, _logger, 1);

        result.Value.Should().ContainSingle().Which.Should().BeSameAs(present);
        _logger.Collector.Count.Should().Be(0);
    }

    [Theory]
    [InlineData(DeletedItems.Include)]
    [InlineData(DeletedItems.Only)]
    [InlineData((DeletedItems)99)] // anything else than Exclude needs the permission
    public void WithDeleted_OtherPermissions_PermissionRequiredErrorAndLoggedWithoutName(DeletedItems deleted)
    {
        var user = NewUser([.. Permissions.All.Except([Permissions.Roles.ReadDeleted])]);

        var result = _roles.WithDeleted(deleted, user, Permissions.Roles.ReadDeleted, _logger, 1, 2.ToGuid());

        result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().Contain("'roles.read-deleted'");
        AssertLogged($"User {user.Id} may not read deleted Role records ({deleted}, id: {2.ToGuid()})");
    }

    [Theory]
    [InlineData(DeletedItems.Include)]
    [InlineData(DeletedItems.Only)]
    public void WithDeleted_Permission_SuccessAndLoggedWithoutName(DeletedItems deleted)
    {
        var user = NewUser(Permissions.Roles.ReadDeleted);

        _roles.WithDeleted(deleted, user, Permissions.Roles.ReadDeleted, _logger, 1).IsSuccess.Should().BeTrue();

        AssertLogged($"User {user.Id} reads deleted Role records ({deleted}, id: (null))");
    }

    // a query that decides access must never include deleted records, unless it refuses deleted records itself;
    // so when this test fails, first check that the new use can't return or use deleted records without the permission of this entity, and doesn't show records that were removed (see WithDeleted), and only then add it here
    // it doesn't notice a use that moves to another query in the same file
    // SqlQuery, FromSql and GetDbConnection find deleted records too, and SoftDeleteChoiceInterceptor doesn't see the tables in their sql; it refuses GetDatabaseValues and Reload (of an entry) for a table with soft delete
    [Fact]
    public void DeletedRecordsIncluded_InSourceCode_OnlyWhereItIsKnownToBeSafe()
    {
        var uses = SourceCode.CountUses(@"\.(IncludingDeletedUnchecked|IgnoreQueryFilters|WithDeleted|GetDatabaseValues(Async)?|Reload(Async)?|SqlQuery(Raw)?|FromSql(Raw|Interpolated)?|GetDbConnection)\b");

        uses.Should().BeEquivalentTo(new Dictionary<string, int>
        {
            ["Application/Authorization/DeletedItemsQueries.cs"] = 1, // after the check of the permission
            ["Application/Common/Infrastructure/SoftDeleteQueries.cs"] = 1, // the method itself
            ["Application/People/Get/GetPersonByIdRequestHandler.cs"] = 2, // the person and their user
            ["Application/People/List/ListPeopleRequestHandler.cs"] = 2, // the person and their user
            ["Application/Roles/Get/GetRoleByIdRequestHandler.cs"] = 1, // the permissions are in their own query
            ["Application/Roles/List/ListRolesRequestHandler.cs"] = 1, // only the role
            ["Application/Users/Access/UserAccessQueries.cs"] = 2, // only how many roles and permissions a user ever had, for the version of their access, which decides no access
            ["Application/Users/Create/CreateUserRequestHandler.cs"] = 1, // only whether a username exists
            ["Application/Users/Current/GetCurrentUserRequestHandler.cs"] = 1, // only to tell a deleted user, who gets no access, from a login that isn't registered
            ["Application/Users/Get/GetUserByIdRequestHandler.cs"] = 2, // the user and their person
            ["Application/Users/List/ListUsersRequestHandler.cs"] = 2, // the user and their person
            ["Application/Users/Register/RegisterUserRequestHandler.cs"] = 1, // only whether a username exists
            ["Application/Users/Update/UpdateUserRequestHandler.cs"] = 1, // only whether a username exists
            ["Infrastructure/Data/Interceptors/SoftDeleteChoiceInterceptor.cs"] = 1, // the name of the method, to recognize it
            ["Infrastructure.Tools.DbUpdater/Program.cs"] = 1, // no query, only the names of the server and the database
            ["Infrastructure/Data/UserRoles/AdministratorSeeder.cs"] = 2, // a login of a deleted user is refused, and whether a username exists
            // other seeding, which has to know every record that exists
            ["Infrastructure.Data.TestData/Users/TestUsersSeeder.cs"] = 2,
            ["Infrastructure/Data/ApplicationDatabaseSeeder.cs"] = 1,
            ["Infrastructure/Data/IanaTimeZones/IanaTimeZonesSeeder.cs"] = 1,
            ["Infrastructure/Data/Iso3166Countries/Iso3166CountriesSeeder.cs"] = 1,
            ["Infrastructure/Data/Labels/LabelsSeeder.cs"] = 1,
            ["Infrastructure/Data/Roles/RolesSeeder.cs"] = 1,
        });
    }

    private void AssertLogged(string message)
    {
        var record = _logger.Collector.GetSnapshot().Should().ContainSingle().Which;
        record.Level.Should().Be(LogLevel.Information);
        record.Message.Should().Be(message);
    }

    private static CurrentUser NewUser(params string[] permissions) => new(Id: 1.ToGuid(), Username: "somebody", Permissions: permissions.ToHashSet());
}
