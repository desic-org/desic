using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Roles.ChangePermissions;
using Desic.Application.Roles.Create;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Desic.Domain.UserPermissions;
using Desic.Domain.Users;
using Desic.Shared.Extensions;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Testing;

namespace Desic.Application.Tests.Unit.Roles.ChangePermissions;

// changing the permissions of a role, and giving them to a new one
// note: removed entities are really deleted here because soft deleting them is up to Infrastructure (see the integration tests)
public class ChangeRolePermissionsRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private const string FormerPermission = "no-longer.exists";
    private static readonly Guid _unknownId = Guid.CreateVersion7();
    private static readonly string[] _allPermissions = [.. Permissions.All];
    private static readonly string[] _required = [Permissions.Roles.Manage, Permissions.Roles.Read];

    private readonly FakeLogger<ChangeRolePermissionsRequestHandler> _logger = new();
    private readonly FakeLogger<CreateRoleRequestHandler> _createLogger = new();

    public ChangeRolePermissionsRequestHandlerTests() : base(o => new(o)) { }

    [Fact]
    public async Task Handle_AddedAndRemoved_SavedTogetherWithNewVersionAndEachOneLogged()
    {
        // arrange: the caller doesn't have what they remove
        var role = await AddRole("role", Permissions.Countries.Read, FormerPermission, Permissions.Labels.Read);
        var other = await AddRole("other", Permissions.Countries.Read);
        var caller = await AddCaller([.. _required, Permissions.People.Read, Permissions.Users.Read, Permissions.Labels.Read]);
        var saves = CountSaves();

        // act
        var result = await Change(caller, role.Id, new ChangeRolePermissions
        {
            AddPermissions = [Permissions.Users.Read, Permissions.Labels.Read, Permissions.People.Read], // already has the second one
            RemovePermissions = [Permissions.Countries.Read, FormerPermission, "unknown"],
        });

        // assert
        result.IsSuccess.Should().BeTrue();
        (await GetPermissions(role.Id)).Should().BeEquivalentTo(Permissions.Labels.Read, Permissions.People.Read, Permissions.Users.Read);
        (await GetPermissions(other.Id)).Should().Equal(Permissions.Countries.Read);
        (await DbContext.Roles.SingleAsync(x => x.Id == role.Id, TestContext.Current.CancellationToken)).Version.Should().NotBe(Guid.Empty);
        saves().Should().Be(1);
        _logger.Collector.GetSnapshot().Select(x => (x.Id.Id, x.Message)).Should().BeEquivalentTo(
        [
            (LogEvents.AddRolePermission, $"Permission {Permissions.Users.Read} added to role {role.Id} by user {caller.Id}"),
            (LogEvents.AddRolePermission, $"Permission {Permissions.People.Read} added to role {role.Id} by user {caller.Id}"),
            (LogEvents.RemoveRolePermission, $"Permission {Permissions.Countries.Read} removed from role {role.Id} by user {caller.Id}"),
            (LogEvents.RemoveRolePermission, $"Permission {FormerPermission} removed from role {role.Id} by user {caller.Id}"),
        ]);
    }

    [Fact]
    public async Task Handle_NothingLeftToChange_SuccessWithoutSaving()
    {
        // arrange
        var role = await AddRole("role", Permissions.Users.Read);
        var caller = await AddCaller([.. _required, Permissions.Users.Read]);
        var saves = CountSaves();

        // act and assert
        (await Change(caller, role.Id, new ChangeRolePermissions())).IsSuccess.Should().BeTrue();
        (await Change(caller, role.Id, new ChangeRolePermissions { AddPermissions = [Permissions.Users.Read], RemovePermissions = ["unknown"] })).IsSuccess.Should().BeTrue();
        saves().Should().Be(0);
        _logger.Collector.Count.Should().Be(0);
    }

    [Fact]
    public async Task Handle_PermissionsThatCallerDoesNotHaveAmongAllowedOnes_AllMissingOnesInErrorAndNothingSaved()
    {
        // arrange
        var role = await AddRole("role", Permissions.Labels.Read);
        var caller = await AddCaller([.. _required, Permissions.Users.Read]);

        // act
        var result = await Change(caller, role.Id, new ChangeRolePermissions { AddPermissions = [Permissions.Users.Read, Permissions.Users.Delete, Permissions.Users.Create], RemovePermissions = [Permissions.Labels.Read] });

        // assert
        result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().EndWith($"missing: {Permissions.Users.Create}, {Permissions.Users.Delete}");
        await AssertNothingSaved(role.Id, Permissions.Labels.Read);
    }

    // otherwise the answer would tell something about the role to someone who only knows its id
    [Fact]
    public async Task Handle_RoleAlreadyHasItButCallerDoesNot_PermissionRequiredError()
    {
        var role = await AddRole("role", Permissions.Users.Create);
        (await Change(await AddCaller(_required), role.Id, new ChangeRolePermissions { AddPermissions = [Permissions.Users.Create] })).Error.Should().BeOfType<PermissionRequiredError>();
    }

    [Fact]
    public async Task Handle_Administrator_ConflictErrorAndNothingSaved()
    {
        await AddAdministratorRole();
        var result = await Change(await AddCaller(_allPermissions), SystemRoles.Administrator.Id, new ChangeRolePermissions { AddPermissions = [Permissions.Users.Read] });
        result.Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.SystemRole);
        await AssertNothingSaved(SystemRoles.Administrator.Id);
    }

    // each pair of checks that follow each other, where both fail: the first one decides the answer
    [Fact]
    public async Task Handle_TwoErrorsAtOnce_FirstCheckDecides()
    {
        // arrange
        await AddAdministratorRole();
        var role = await AddRole("role");
        var withoutRead = await AddCaller([Permissions.Roles.Manage]);
        var caller = await AddCaller(_required);
        var forbidden = new ChangeRolePermissions { AddPermissions = [Permissions.Users.Create] };
        var outdated = 1.ToGuid();

        // act and assert
        (await Change(withoutRead, _unknownId, new ChangeRolePermissions())).Error.Should().BeOfType<PermissionRequiredError>("the caller comes before the role");
        (await Change(caller, _unknownId, forbidden)).Error.Should().BeOfType<NotFoundError>("the role comes before the permissions").Which.Item.Should().Be(NotFoundItem.Role);
        (await Change(caller, SystemRoles.Administrator.Id, forbidden)).Error.Should().BeOfType<ConflictError>("a system role comes before the permissions");
        (await Change(caller, role.Id, forbidden, outdated)).Error.Should().BeOfType<PermissionRequiredError>("loading it again wouldn't help");
        (await Change(caller, role.Id, new ChangeRolePermissions(), outdated)).Error.Should().BeOfType<VersionMismatchError>("only the last check is left");
    }

    // simulates a concurrent request between loading the role and saving; nothing of this request is saved then
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ConcurrentChangeOnSave_VersionMismatchError(bool sameChange)
    {
        var role = await AddRole("role");
        var caller = await AddCaller([.. _required, Permissions.Users.Read]);
        DbContext.SavingChanges += (_, _) => throw (sameChange ? new UniqueConstraintException("unique constraint violated") : new DbUpdateConcurrencyException("changed"));

        (await Change(caller, role.Id, new ChangeRolePermissions { AddPermissions = [Permissions.Users.Read] })).Error.Should().BeOfType<VersionMismatchError>();

        _logger.Collector.Count.Should().Be(0);
    }

    // the caller of the request has what they had when it started, see the integration tests for more cases
    [Theory]
    [InlineData(Permissions.Roles.Manage)]
    [InlineData(Permissions.Roles.Read)]
    public async Task Handle_CallerLostRequiredPermission_PermissionRequiredErrorWithIt(string lost)
    {
        var role = await AddRole("role");
        var stored = await AddCaller([.. _required.Except([lost])]);

        var result = await Change(stored with { Permissions = _allPermissions.ToHashSet(), IsAdministrator = true }, role.Id, new ChangeRolePermissions { AddPermissions = [Permissions.Users.Read] });

        result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().Be($"This requires the permission '{lost}'");
        await AssertNothingSaved(role.Id);
    }

    [Fact]
    public async Task Create_WithPermissions_SavedTogetherReturnedInOrderAndEachOneLogged()
    {
        // arrange
        var caller = await AddCaller([Permissions.Roles.Manage, Permissions.Users.Read, Permissions.People.Read]);
        var saves = CountSaves();

        // act
        var result = await Create(caller, "new", Permissions.Users.Read, Permissions.People.Read);

        // assert
        var id = result.Value.Id;
        result.Value.Model!.Permissions.Should().Equal(Permissions.People.Read, Permissions.Users.Read);
        (await GetPermissions(id)).Should().BeEquivalentTo(Permissions.People.Read, Permissions.Users.Read);
        saves().Should().Be(1);
        _createLogger.Collector.GetSnapshot().Select(x => (x.Id.Id, x.Message)).Should().Equal(
            (LogEvents.CreateRole, $"Role {id} created by user {caller.Id}"),
            (LogEvents.AddRolePermission, $"Permission {Permissions.Users.Read} added to role {id} by user {caller.Id}"),
            (LogEvents.AddRolePermission, $"Permission {Permissions.People.Read} added to role {id} by user {caller.Id}"));
    }

    [Fact]
    public async Task Create_PermissionsThatCallerDoesNotHaveAmongAllowedOnes_AllMissingOnesInErrorAndNothingSavedEvenIfNameExists()
    {
        // arrange
        await AddRole("existing");
        var caller = await AddCaller([Permissions.Roles.Manage, Permissions.Users.Read]);

        // act and assert
        foreach (var name in new[] { "new", "existing" })
        {
            var result = await Create(caller, name, Permissions.Users.Read, Permissions.Users.Delete, Permissions.Users.Create);
            result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().EndWith($"missing: {Permissions.Users.Create}, {Permissions.Users.Delete}");
        }
        (await Create(caller, "existing", Permissions.Users.Read)).Error.Should().BeOfType<ConflictError>();
        DbContext.ChangeTracker.HasChanges().Should().BeFalse();
        (await DbContext.Roles.CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
        (await DbContext.RolePermissions.AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Create_CallerLostManage_PermissionRequiredErrorOnlyWithPermissions()
    {
        var stored = await AddCaller([Permissions.Users.Read]);
        var atStart = stored with { Permissions = _allPermissions.ToHashSet(), IsAdministrator = true };
        (await Create(atStart, "with", Permissions.Users.Read)).Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().Be($"This requires the permission '{Permissions.Roles.Manage}'");
        (await Create(atStart, "without")).IsSuccess.Should().BeTrue(); // gives nothing out, so as before
    }

    [Fact]
    public void Validators_Lists_SameRulesKeyedAsInRequestBody()
    {
        // arrange
        var tooLong = new string('x', Permissions.MaxLength + 1);
        List<string> tooMany = [.. Enumerable.Range(0, 101).Select(x => $"key-{x}")];

        // act and assert: the rules themselves are tested with ChangeUserAccessValidatorTests, this is whether each list has them
        Keys([.. _allPermissions], [FormerPermission]).Should().BeEmpty();
        Keys(["unknown", null!], [tooLong, " "]).Should().Equal("AddPermissions[0]", "AddPermissions[1]", "RemovePermissions[0]", "RemovePermissions[1]");
        Keys(tooMany, [.. tooMany.Select(x => x + "x")]).Should().Equal("AddPermissions", "RemovePermissions");
        Keys([Permissions.Users.Read, Permissions.Users.Read], ["x", "x"]).Should().Equal("AddPermissions", "RemovePermissions");
        Keys([Permissions.Users.Read], [Permissions.Users.Read]).Should().Equal("RemovePermissions");
        Keys(null!, null!).Should().Equal("AddPermissions", "RemovePermissions");

        CreateKeys([.. _allPermissions]).Should().BeEmpty();
        CreateKeys(["unknown", null!]).Should().Equal("Permissions[0]", "Permissions[1]");
        CreateKeys(tooMany).Should().Equal("Permissions");
        CreateKeys([Permissions.Users.Read, Permissions.Users.Read]).Should().Equal("Permissions");
        CreateKeys(null!).Should().Equal("Permissions");

        static IEnumerable<string> Keys(IReadOnlyList<string> add, IReadOnlyList<string> remove) => new ChangeRolePermissionsRequestValidator()
            .Validate(new ChangeRolePermissionsRequest { CurrentUser = TestCallers.Nobody, Model = new ChangeRolePermissions { AddPermissions = add, RemovePermissions = remove }, RoleId = _unknownId, Version = _unknownId })
            .Errors.Select(x => x.PropertyName);
        static IEnumerable<string> CreateKeys(IReadOnlyList<string> permissions) => new CreateRoleRequestValidator()
            .Validate(new CreateRoleRequest { CurrentUser = TestCallers.Nobody, Model = new CreateRole { Name = "name", Permissions = permissions } })
            .Errors.Select(x => x.PropertyName);
    }

    #region helpers
    private async Task AddAdministratorRole()
    {
        DbContext.Roles.Add(SystemRoles.Administrator.ToEntity());
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    // stored with their access, because the handlers read it again
    private async Task<CurrentUser> AddCaller(string[] permissions)
    {
        var id = DbContext.CreateSequentialGuid();
        DbContext.Users.Add(new User { PersonId = Guid.CreateVersion7(), Id = id, IsActive = true, Username = $"user-{id}" });
        DbContext.UserPermissions.AddRange(permissions.Select(x => new UserPermission { Id = DbContext.CreateSequentialGuid(), Permission = x, UserId = id }));
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return new CurrentUser(Id: id, Username: "caller", Permissions: permissions.ToHashSet());
    }

    private async Task<Role> AddRole(string name, params string[] permissions)
    {
        var role = new Role { Id = DbContext.CreateSequentialGuid(), Name = name };
        DbContext.Roles.Add(role);
        DbContext.RolePermissions.AddRange(permissions.Select(x => new RolePermission { Id = DbContext.CreateSequentialGuid(), Permission = x, RoleId = role.Id }));
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return role;
    }

    private async Task AssertNothingSaved(Guid roleId, params string[] expected)
    {
        DbContext.ChangeTracker.HasChanges().Should().BeFalse("otherwise a later save in the same request would save them after all");
        (await GetPermissions(roleId)).Should().BeEquivalentTo(expected);
        _logger.Collector.Count.Should().Be(0);
    }

    private Func<int> CountSaves()
    {
        var count = 0;
        DbContext.SavingChanges += (_, _) => count++;
        return () => count;
    }

    private Task<List<string>> GetPermissions(Guid roleId) => DbContext.RolePermissions.Where(x => x.RoleId == roleId).Select(x => x.Permission).ToListAsync(TestContext.Current.CancellationToken);

    // roles have the default version here until they are changed, because giving a new one another version is up to Infrastructure
    private Task<Result<Success>> Change(CurrentUser caller, Guid roleId, ChangeRolePermissions changes, Guid version = default)
        => new ChangeRolePermissionsRequestHandler(_logger, DbContext).Handle(new ChangeRolePermissionsRequest { CurrentUser = caller, Model = changes, RoleId = roleId, Version = version }, TestContext.Current.CancellationToken);

    private Task<Result<CreateRoleResult>> Create(CurrentUser caller, string name, params string[] permissions)
        => new CreateRoleRequestHandler(_createLogger, DbContext).Handle(new CreateRoleRequest { CurrentUser = caller, Model = new CreateRole { Name = name, Permissions = permissions }, ReturnRepresentation = true }, TestContext.Current.CancellationToken);
    #endregion
}
