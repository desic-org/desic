using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Users.Access;
using Desic.Application.Users.Access.Change;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Desic.Domain.UserIdentities;
using Desic.Domain.UserPermissions;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Desic.Shared.Extensions;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Testing;

namespace Desic.Application.Tests.Unit.Users.Access.Change;


// note: removed entities are really deleted here because soft deleting them is up to Infrastructure (see the integration tests)
public class ChangeUserAccessRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private const string FormerPermission = "no-longer.exists";
    private static readonly Guid _administratorRoleId = SystemRoles.Administrator.Id;
    private static readonly Guid _unknownId = Guid.CreateVersion7();
    private static readonly string[] _allPermissions = [.. Permissions.All];
    private static readonly string[] _required = [Permissions.Users.ManageAccess, Permissions.Users.ReadAccess];

    private readonly FakeLogger<ChangeUserAccessRequestHandler> _logger = new();

    public ChangeUserAccessRequestHandlerTests() : base(o => new(o))
    {
        DbContext.Roles.Add(SystemRoles.Administrator.ToEntity());
        DbContext.SaveChanges();
    }

    [Fact]
    public async Task Handle_AllKindsOfChanges_SavedTogetherAndEachOneLogged()
    {
        // arrange
        var (added, removed, kept) = (await AddRole("added", Permissions.People.Read, FormerPermission), await AddRole("removed"), await AddRole("kept"));
        var userId = await AddUser(roleIds: [removed, kept], permissions: [Permissions.Countries.Read, FormerPermission, Permissions.Labels.Read]);
        var caller = await AddCaller([.. _required, Permissions.People.Read, Permissions.Users.Read]);
        var saves = CountSaves();

        // act
        var result = await Send(caller, userId, new ChangeUserAccess
        {
            AddRoleIds = [added, kept], // already has the last one
            RemoveRoleIds = [removed, _unknownId],
            AddPermissions = [Permissions.Users.Read, Permissions.People.Read],
            RemovePermissions = [Permissions.Countries.Read, FormerPermission, Permissions.Processes.Read], // doesn't have the last one
        });

        // assert
        result.IsSuccess.Should().BeTrue();
        (await GetAccess(userId)).Should().BeEquivalentTo($"{added}", $"{kept}", Permissions.Labels.Read, Permissions.People.Read, Permissions.Users.Read);
        saves().Should().Be(1);
        _logger.Collector.GetSnapshot().Select(x => (x.Id.Id, x.Message)).Should().BeEquivalentTo(
        [
            (LogEvents.AddUserRole, $"Role {added} given to user {userId} by user {caller.Id}"),
            (LogEvents.AddUserPermission, $"Permission {Permissions.Users.Read} given to user {userId} by user {caller.Id}"),
            (LogEvents.AddUserPermission, $"Permission {Permissions.People.Read} given to user {userId} by user {caller.Id}"),
            (LogEvents.RemoveUserRole, $"Role {removed} taken away from user {userId} by user {caller.Id}"),
            (LogEvents.RemoveUserPermission, $"Permission {Permissions.Countries.Read} taken away from user {userId} by user {caller.Id}"),
            (LogEvents.RemoveUserPermission, $"Permission {FormerPermission} taken away from user {userId} by user {caller.Id}"),
        ]);
    }

    [Fact]
    public async Task Handle_NothingLeftToChange_SuccessWithoutSaving()
    {
        // arrange
        var roleId = await AddRole("role");
        var userId = await AddUser(roleIds: [roleId], permissions: [Permissions.Users.Read]);
        var caller = await AddCaller([.. _required, Permissions.Users.Read]);
        var saves = CountSaves();

        // act and assert
        (await Send(caller, userId, new ChangeUserAccess())).IsSuccess.Should().BeTrue();
        (await Send(caller, userId, new ChangeUserAccess { AddRoleIds = [roleId], RemoveRoleIds = [_unknownId], AddPermissions = [Permissions.Users.Read], RemovePermissions = ["unknown"] })).IsSuccess.Should().BeTrue();
        saves().Should().Be(0);
        _logger.Collector.Count.Should().Be(0);
    }

    [Fact]
    public async Task Handle_PermissionsThatCallerDoesNotHaveAmongAllowedOnes_AllMissingOnesInErrorAndNothingSaved()
    {
        // arrange
        var roleId = await AddRole("role");
        var userId = await AddUser(permissions: [Permissions.Labels.Read]);
        var caller = await AddCaller([.. _required, Permissions.Users.Read]);

        // act
        var result = await Send(caller, userId, new ChangeUserAccess { AddRoleIds = [roleId], AddPermissions = [Permissions.Users.Read, Permissions.Users.Delete, Permissions.Users.Create], RemovePermissions = [Permissions.Labels.Read] });

        // assert
        result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().EndWith($"missing: {Permissions.Users.Create}, {Permissions.Users.Delete}");
        await AssertNothingSaved(userId, Permissions.Labels.Read);
    }

    [Fact]
    public async Task Handle_RolesOfWhichCallerMissesPermissionsAmongAllowedOnes_AllMissingOnesInErrorAndNothingSaved()
    {
        // arrange
        var allowed = await AddRole("allowed", Permissions.Users.Read, FormerPermission); // nobody can have the last one
        var (first, second) = (await AddRole("first", Permissions.Users.Create, Permissions.Users.Read), await AddRole("second", Permissions.Users.Delete, Permissions.Users.Create));
        var userId = await AddUser(permissions: [Permissions.Labels.Read]);
        var caller = await AddCaller([.. _required, Permissions.Users.Read]);

        // act
        var result = await Send(caller, userId, new ChangeUserAccess { AddRoleIds = [allowed, first, second], AddPermissions = [Permissions.Users.Read], RemovePermissions = [Permissions.Labels.Read] });

        // assert
        result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().EndWith($"missing: {Permissions.Users.Create}, {Permissions.Users.Delete}");
        await AssertNothingSaved(userId, Permissions.Labels.Read);
        (await Send(caller, userId, new ChangeUserAccess { AddRoleIds = [allowed] })).IsSuccess.Should().BeTrue(); // so it was only because of the others
    }

    // an addition of the same request never counts as something that the caller has
    [Fact]
    public async Task Handle_CallerGivesThemselvesPermissionAndRoleThatNeedsIt_PermissionRequiredErrorAndNothingSaved()
    {
        // arrange
        var roleId = await AddRole("role", Permissions.Users.Create);
        var caller = await AddCaller(_required);

        // act and assert
        (await Send(caller, caller.Id, new ChangeUserAccess { AddRoleIds = [roleId], AddPermissions = [Permissions.Users.Create] })).Error.Should().BeOfType<PermissionRequiredError>();
        (await Send(caller, caller.Id, new ChangeUserAccess { AddRoleIds = [roleId] })).Error.Should().BeOfType<PermissionRequiredError>();
        await AssertNothingSaved(caller.Id, _required);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_AdministratorAmongOtherRolesByNonAdministratorWithEveryPermission_PermissionRequiredErrorAndNothingSaved(bool add)
    {
        // arrange
        await AddUser(roleIds: [_administratorRoleId]); // so the last administrator rule doesn't apply
        var roleId = await AddRole("role");
        var userId = add ? await AddUser() : await AddUser(roleIds: [roleId, _administratorRoleId]);
        var changes = add ? new ChangeUserAccess { AddRoleIds = [roleId, _administratorRoleId] } : new ChangeUserAccess { RemoveRoleIds = [roleId, _administratorRoleId] };

        // act
        var result = await Send(await AddCaller(_allPermissions), userId, changes);

        // assert
        result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().StartWith("Only administrators");
        await AssertNothingSaved(userId, add ? [] : [$"{roleId}", $"{_administratorRoleId}"]);
        (await Send(await AddCaller([], isAdministrator: true), userId, changes)).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Handle_LastAdministratorWhoCanSignInRemovedAmongAllowedChanges_ConflictErrorAndNothingSaved(bool otherIsActive, bool otherHasLogin)
    {
        // arrange
        var caller = await AddCaller([], isAdministrator: true);
        await AddUser(roleIds: [_administratorRoleId], isActive: otherIsActive, hasLogin: otherHasLogin);

        // act: also when they give themselves every permission instead
        var result = await Send(caller, caller.Id, new ChangeUserAccess { RemoveRoleIds = [_administratorRoleId], AddPermissions = _allPermissions });

        // assert
        result.Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.LastAdministrator);
        await AssertNothingSaved(caller.Id, $"{_administratorRoleId}");
    }

    // otherwise the answer would tell what a user has
    [Fact]
    public async Task Handle_AlreadyThereOrNotThereButCallerMayNotChangeIt_PermissionRequiredError()
    {
        // arrange
        var roleId = await AddRole("role", Permissions.Users.Create);
        var userId = await AddUser(roleIds: [roleId, _administratorRoleId], permissions: [Permissions.Users.Create]);
        var caller = await AddCaller(_required);
        var everything = await AddCaller(_allPermissions);

        // act and assert
        (await Send(caller, userId, new ChangeUserAccess { AddPermissions = [Permissions.Users.Create] })).Error.Should().BeOfType<PermissionRequiredError>();
        (await Send(caller, userId, new ChangeUserAccess { AddRoleIds = [roleId] })).Error.Should().BeOfType<PermissionRequiredError>();
        (await Send(everything, userId, new ChangeUserAccess { AddRoleIds = [_administratorRoleId] })).Error.Should().BeOfType<PermissionRequiredError>();
        (await Send(everything, await AddUser(), new ChangeUserAccess { RemoveRoleIds = [_administratorRoleId] })).Error.Should().BeOfType<PermissionRequiredError>();
    }

    [Fact]
    public async Task Handle_RemovesWhatCallerDoesNotHave_Removed()
    {
        var roleId = await AddRole("role", Permissions.Users.Create);
        var userId = await AddUser(roleIds: [roleId], permissions: [Permissions.Users.Delete]);

        (await Send(await AddCaller(_required), userId, new ChangeUserAccess { RemoveRoleIds = [roleId], RemovePermissions = [Permissions.Users.Delete] })).IsSuccess.Should().BeTrue();

        (await GetAccess(userId)).Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_UnknownRoles_ValidationErrorWithAllOfThemKeyedByPlace()
    {
        // arrange
        var roleId = await AddRole("role");
        var userId = await AddUser();

        // act
        var result = await Send(await AddCaller(_required), userId, new ChangeUserAccess { AddRoleIds = [1.ToGuid(), roleId, 2.ToGuid()] });

        // assert
        result.Error.Should().BeOfType<ValidationError>().Which.Failures.Should().BeEquivalentTo(new Dictionary<string, string[]>
        {
            ["AddRoleIds[0]"] = [$"Role with id '{1.ToGuid()}' was not found"],
            ["AddRoleIds[2]"] = [$"Role with id '{2.ToGuid()}' was not found"],
        });
        await AssertNothingSaved(userId);
    }

    // each pair of checks that follow each other, where both fail: the first one decides the answer
    [Fact]
    public async Task Handle_TwoErrorsAtOnce_FirstCheckDecides()
    {
        // arrange
        var lastAdministratorId = await AddUser(roleIds: [_administratorRoleId]);
        var userId = await AddUser();
        var withoutAccess = await AddCaller([Permissions.Users.ManageAccess]);
        var caller = await AddCaller(_required);
        var administrator = await AddCaller([], isAdministrator: true, hasLogin: false);
        var outdated = 1.ToGuid();

        // act and assert
        (await Send(withoutAccess, _unknownId, new ChangeUserAccess())).Error.Should().BeOfType<PermissionRequiredError>("the caller comes before the user");
        (await Send(caller, _unknownId, new ChangeUserAccess { AddRoleIds = [_unknownId] })).Error.Should().BeOfType<NotFoundError>("the user comes before the roles").Which.Item.Should().Be(NotFoundItem.User);
        (await Send(caller, userId, new ChangeUserAccess { AddRoleIds = [_unknownId], AddPermissions = [Permissions.Users.Create] })).Error.Should().BeOfType<ValidationError>("the roles come before the permissions of the caller");
        (await Send(caller, userId, new ChangeUserAccess { AddRoleIds = [_administratorRoleId], AddPermissions = [Permissions.Users.Create] })).Error.Should().BeOfType<PermissionRequiredError>()
            .Which.Message.Should().EndWith($"missing: {Permissions.Users.Create}", "the permissions come before the role Administrator");
        (await Send(caller, userId, new ChangeUserAccess { AddPermissions = [Permissions.Users.Create] }, outdated)).Error.Should().BeOfType<PermissionRequiredError>("loading it again wouldn't help");
        (await Send(caller, userId, new ChangeUserAccess { AddRoleIds = [_administratorRoleId] }, outdated)).Error.Should().BeOfType<PermissionRequiredError>("loading it again wouldn't help");
        (await Send(caller, lastAdministratorId, new ChangeUserAccess { RemoveRoleIds = [_administratorRoleId] }, outdated)).Error.Should().BeOfType<PermissionRequiredError>("loading it again wouldn't help");
        (await Send(administrator, lastAdministratorId, new ChangeUserAccess { RemoveRoleIds = [_administratorRoleId] }, outdated)).Error.Should().BeOfType<VersionMismatchError>("the version comes before the last administrator");
        (await Send(administrator, lastAdministratorId, new ChangeUserAccess { RemoveRoleIds = [_administratorRoleId] })).Error.Should().BeOfType<ConflictError>("only the last check is left");
    }

    [Fact]
    public async Task Handle_OtherVersion_VersionMismatchErrorAndNothingSavedAlsoWhenNothingIsLeftToChange()
    {
        var userId = await AddUser(permissions: [Permissions.Users.Read]);
        var caller = await AddCaller([.. _required, Permissions.Users.Read]);
        (await Send(caller, userId, new ChangeUserAccess { RemovePermissions = [Permissions.Users.Read] }, 1.ToGuid())).Error.Should().BeOfType<VersionMismatchError>();
        (await Send(caller, userId, new ChangeUserAccess { AddPermissions = [Permissions.Users.Read] }, 1.ToGuid())).Error.Should().BeOfType<VersionMismatchError>();
        await AssertNothingSaved(userId, Permissions.Users.Read);
    }

    // simulates a concurrent request making the same change after the check but before saving; nothing of this request is saved then
    [Fact]
    public async Task Handle_UniqueConstraintViolatedOnSave_VersionMismatchError()
    {
        var userId = await AddUser();
        var caller = await AddCaller([.. _required, Permissions.Users.Read]);
        DbContext.SavingChanges += (_, _) => throw new UniqueConstraintException("unique constraint violated");

        (await Send(caller, userId, new ChangeUserAccess { AddPermissions = [Permissions.Users.Read] })).Error.Should().BeOfType<VersionMismatchError>();

        _logger.Collector.Count.Should().Be(0);
    }

    // the caller of the request has what they had when it started, see the integration tests for all cases
    [Theory]
    [InlineData(Permissions.Users.ManageAccess)]
    [InlineData(Permissions.Users.ReadAccess)]
    public async Task Handle_CallerLostRequiredPermission_PermissionRequiredErrorWithIt(string lost)
    {
        var userId = await AddUser();
        var stored = await AddCaller([.. _required.Except([lost])]);

        var result = await Send(stored with { Permissions = _allPermissions.ToHashSet(), IsAdministrator = true }, userId, new ChangeUserAccess { AddPermissions = [Permissions.Users.Read] });

        result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().Be($"This requires the permission '{lost}'");
        await AssertNothingSaved(userId);
    }

    [Fact]
    public async Task Handle_CallerDisabled_UserNotActiveError()
    {
        var userId = await AddUser();
        var id = await AddUser(permissions: _allPermissions, isActive: false);
        (await Send(NewCaller(id, _allPermissions, isAdministrator: true), userId, new ChangeUserAccess { AddPermissions = [Permissions.Users.Read] })).Error.Should().BeOfType<UserNotActiveError>();
        await AssertNothingSaved(userId);
    }

    #region helpers
    // stored with their access, because the handler reads it again
    private async Task<CurrentUser> AddCaller(string[] permissions, bool isAdministrator = false, bool hasLogin = true)
        => NewCaller(await AddUser(roleIds: isAdministrator ? [_administratorRoleId] : [], permissions: permissions, hasLogin: hasLogin), permissions, isAdministrator);

    private static CurrentUser NewCaller(Guid id, string[] permissions, bool isAdministrator)
        => new(Id: id, Username: "caller", Permissions: (isAdministrator ? _allPermissions : permissions).ToHashSet()) { IsAdministrator = isAdministrator };

    private async Task<Guid> AddRole(string name, params string[] permissions)
    {
        var role = new Role { Id = DbContext.CreateSequentialGuid(), Name = name };
        DbContext.Roles.Add(role);
        DbContext.RolePermissions.AddRange(permissions.Select(x => new RolePermission { Id = DbContext.CreateSequentialGuid(), Permission = x, RoleId = role.Id }));
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return role.Id;
    }

    private async Task<Guid> AddUser(Guid[]? roleIds = null, string[]? permissions = null, bool isActive = true, bool hasLogin = true)
    {
        var id = DbContext.CreateSequentialGuid();
        DbContext.Users.Add(new User { PersonId = Guid.CreateVersion7(), Id = id, IsActive = isActive, Username = $"user-{id}" });
        if (hasLogin) DbContext.UserIdentities.Add(new UserIdentity { Id = DbContext.CreateSequentialGuid(), Issuer = "issuer", Subject = $"{id}", UserId = id });
        DbContext.UserRoles.AddRange((roleIds ?? []).Select(x => new UserRole { Id = DbContext.CreateSequentialGuid(), RoleId = x, UserId = id }));
        DbContext.UserPermissions.AddRange((permissions ?? []).Select(x => new UserPermission { Id = DbContext.CreateSequentialGuid(), Permission = x, UserId = id }));
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return id;
    }

    // the ids of the roles and the direct permissions, as saved; the changes that are only tracked would be saved by this
    private async Task<List<string>> GetAccess(Guid userId)
    {
        DbContext.ChangeTracker.HasChanges().Should().BeFalse("otherwise a later save in the same request would save them after all");
        var roleIds = await DbContext.UserRoles.Where(x => x.UserId == userId).Select(x => x.RoleId).ToListAsync(TestContext.Current.CancellationToken);
        var permissions = await DbContext.UserPermissions.Where(x => x.UserId == userId).Select(x => x.Permission).ToListAsync(TestContext.Current.CancellationToken);
        return [.. roleIds.Select(x => $"{x}"), .. permissions];
    }

    private async Task AssertNothingSaved(Guid userId, params string[] expected)
    {
        (await GetAccess(userId)).Should().BeEquivalentTo(expected);
        _logger.Collector.Count.Should().Be(0);
    }

    private Func<int> CountSaves()
    {
        var count = 0;
        DbContext.SavingChanges += (_, _) => count++;
        return () => count;
    }

    // with the current version, unless the test states another one
    private async Task<Result<Success>> Send(CurrentUser caller, Guid userId, ChangeUserAccess changes, Guid? version = null)
        => await new ChangeUserAccessRequestHandler(_logger, DbContext).Handle(new ChangeUserAccessRequest
        {
            CurrentUser = caller,
            Model = changes,
            UserId = userId,
            Version = version ?? (await DbContext.GetUserAccessAsync(userId, TestContext.Current.CancellationToken))?.Version ?? Guid.Empty,
        }, TestContext.Current.CancellationToken);
    #endregion
}
