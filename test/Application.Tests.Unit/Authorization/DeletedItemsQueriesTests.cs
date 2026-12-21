using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common.Models;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using System.Text.RegularExpressions;

namespace Desic.Application.Tests.Unit.Authorization;

// what is found is tested with a database (DeletedItemsTests of the integration tests)
public class DeletedItemsQueriesTests
{
    private readonly FakeLogger<DeletedItemsQueriesTests> _logger = new();
    private readonly IQueryable<Role> _roles = new List<Role>().AsQueryable();

    [Fact]
    public void WithDeleted_Exclude_SameQueryWithoutPermissionAndNothingLogged()
    {
        var result = _roles.WithDeleted(DeletedItems.Exclude, NewUser(), Permissions.Roles.ReadDeleted, _logger, 1);

        result.Value.Should().BeSameAs(_roles);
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

    // the filter must never be ignored in a query that decides access, unless that refuses deleted records itself, and it is always ignored in the whole query, even when only a subquery asks for it;
    // so when this test fails, first check that the new use can't return or use deleted records without the permission of this entity, and that no other table in its query shows records that were removed (see WithDeleted), and only then add it here
    // it doesn't notice a use that moves to another query in the same file, or another table in a query that is already here
    // GetDatabaseValues and Reload (of an entry), SqlQuery and GetDbConnection never use the filter
    [Fact]
    public void SoftDeleteFilterIgnored_InSourceCode_OnlyWhereItIsKnownToBeSafe()
    {
        var source = Path.Combine(GetSolutionFolder(), "src");
        var uses = Directory.EnumerateDirectories(source).Where(x => Path.GetFileName(x) != "web").SelectMany(x => Directory.EnumerateFiles(x, "*.cs", SearchOption.AllDirectories))
            .Select(x => (Path: Path.GetRelativePath(source, x).Replace('\\', '/'), FullPath: x))
            .Where(x => !x.Path.Split('/').Any(part => part is "bin" or "obj"))
            .Select(x => (x.Path, Count: Regex.Count(File.ReadAllText(x.FullPath), @"\.(IgnoreSoftDeleteFilter|IgnoreQueryFilters|WithDeleted|GetDatabaseValues(Async)?|Reload(Async)?|SqlQuery(Raw)?|GetDbConnection)\b", RegexOptions.None, TimeSpan.FromSeconds(1))))
            .Where(x => x.Count > 0)
            .ToDictionary(x => x.Path, x => x.Count);

        uses.Should().BeEquivalentTo(new Dictionary<string, int>
        {
            ["Application/Authorization/DeletedItemsQueries.cs"] = 1, // after the check of the permission
            ["Application/Common/Infrastructure/QueryFilters.cs"] = 1, // the method itself
            ["Application/People/Get/GetPersonByIdRequestHandler.cs"] = 3, // the person with their user, and contact details with the same deleted date as the person
            ["Application/People/List/ListPeopleRequestHandler.cs"] = 1, // with their user
            ["Application/Roles/Get/GetRoleByIdRequestHandler.cs"] = 1, // the permissions are in their own query
            ["Application/Roles/List/ListRolesRequestHandler.cs"] = 1, // only the role
            ["Application/Users/Create/CreateUserRequestHandler.cs"] = 1, // only whether a username exists
            ["Application/Users/Current/GetCurrentUserRequestHandler.cs"] = 1, // only to tell a deleted user, who gets no access, from a login that isn't registered
            ["Application/Users/Get/GetUserByIdRequestHandler.cs"] = 1, // with their person
            ["Application/Users/List/ListUsersRequestHandler.cs"] = 1, // with their person
            ["Application/Users/Register/RegisterUserRequestHandler.cs"] = 1, // only whether a username exists
            ["Application/Users/Update/UpdateUserRequestHandler.cs"] = 1, // only whether a username exists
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

    private static string GetSolutionFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Desic.slnx"))) folder = folder.Parent ?? throw new InvalidOperationException("The solution folder was not found");
        return folder.FullName;
    }
}
