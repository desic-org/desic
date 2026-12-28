using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users.Access;
using Desic.Application.Users.Access.AddPermission;
using Desic.Application.Users.Access.AddRole;
using Desic.Application.Users.Access.Get;
using Desic.Application.Users.Access.RemovePermission;
using Desic.Application.Users.Access.RemoveRole;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Desic.Domain.UserIdentities;
using Desic.Domain.UserPermissions;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.Users.Access;

// note: removed entities are really deleted here because soft deleting them is up to Infrastructure (see the integration tests)
public class UserAccessRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private static readonly Guid _administratorRoleId = SystemRoles.Administrator.Id;
    private static readonly CurrentUser _administrator = NewCaller([.. Permissions.All]) with { IsAdministrator = true };
    private static readonly CurrentUser _everyPermissionButNotAdministrator = NewCaller([.. Permissions.All]);

    public UserAccessRequestHandlerTests() : base(o => new(o))
    {
        DbContext.Roles.Add(SystemRoles.Administrator.ToEntity());
        DbContext.SaveChanges();
    }

    [Fact]
    public async Task Get_RolesAndDirectPermissions_SourcesAndCombinedPermissions()
    {
        // arrange
        var viewer = await AddRole("Viewer", Permissions.Users.Read, Permissions.Countries.Read, "no-longer.exists");
        var empty = await AddRole("Empty");
        var userId = await AddUser(roleIds: [viewer, empty], permissions: [Permissions.Users.Read, Permissions.Roles.Read, "no-longer.exists"]);
        await AddUser(roleIds: [_administratorRoleId], permissions: [Permissions.Users.Create]); // another user

        // act
        var result = await Get(userId);

        // assert
        result.Value.Roles.Select(x => x.Name).Should().Equal("Empty", "Viewer");
        result.Value.Roles[0].Permissions.Should().BeEmpty();
        result.Value.Roles[1].Permissions.Should().Equal(Permissions.Countries.Read, Permissions.Users.Read);
        result.Value.DirectPermissions.Should().Equal(Permissions.Roles.Read, Permissions.Users.Read);
        result.Value.Permissions.Should().Equal(Permissions.Countries.Read, Permissions.Roles.Read, Permissions.Users.Read);
        result.Value.Username.Should().Be($"user-{userId}");
    }

    [Fact]
    public async Task Get_Administrator_AllPermissions()
        => (await Get(await AddUser(roleIds: [_administratorRoleId]))).Value.Permissions.Should().BeEquivalentTo(Permissions.All);

    [Fact]
    public async Task All_UnknownUser_NotFoundError()
    {
        var id = Guid.CreateVersion7();
        (await Get(id)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.User);
        (await GiveRole(_administrator, id, _administratorRoleId)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.User);
        (await TakeRole(_administrator, id, _administratorRoleId)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.User);
        (await GivePermission(_administrator, id, Permissions.Users.Read)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.User);
        (await TakePermission(id, Permissions.Users.Read)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.User);
    }

    [Fact]
    public async Task AddRole_CallerHasAllItsPermissions_AddedOnce()
    {
        // arrange
        var userId = await AddUser();
        var roleId = await AddRole("role", Permissions.Users.Read, Permissions.Countries.Read, "no-longer.exists");
        var caller = NewCaller(Permissions.Users.Read, Permissions.Countries.Read);

        // act
        var first = await GiveRole(caller, userId, roleId);
        var second = await GiveRole(caller, userId, roleId);

        // assert
        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        (await GetRoleIds(userId)).Should().Equal(roleId);
    }

    [Fact]
    public async Task AddRole_CallerMissesOneOfItsPermissions_PermissionRequiredErrorAndNotAdded()
    {
        // arrange
        var userId = await AddUser();
        var roleId = await AddRole("role", Permissions.Users.Read, Permissions.Users.Create);

        // act
        var result = await GiveRole(NewCaller(Permissions.Users.ManageAccess, Permissions.Users.Read), userId, roleId);

        // assert
        result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().Contain(Permissions.Users.Create).And.NotContain(Permissions.Users.Read);
        (await GetRoleIds(userId)).Should().BeEmpty();
    }

    [Fact]
    public async Task AddRole_UnknownRole_NotFoundError() => (await GiveRole(_administrator, await AddUser(), Guid.CreateVersion7())).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Role);

    [Fact]
    public async Task AddAndRemoveRole_AdministratorByNonAdministrator_PermissionRequiredErrorAndNothingChanged()
    {
        // arrange
        var administratorId = await AddUser(roleIds: [_administratorRoleId]);
        await AddUser(roleIds: [_administratorRoleId]); // so the last administrator rule doesn't apply
        var userId = await AddUser();

        // act and assert
        (await GiveRole(_everyPermissionButNotAdministrator, userId, _administratorRoleId)).Error.Should().BeOfType<PermissionRequiredError>();
        (await TakeRole(_everyPermissionButNotAdministrator, administratorId, _administratorRoleId)).Error.Should().BeOfType<PermissionRequiredError>();
        (await GetRoleIds(userId)).Should().BeEmpty();
        (await GetRoleIds(administratorId)).Should().Equal(_administratorRoleId);
    }

    [Fact]
    public async Task AddAndRemoveRole_AdministratorByAdministrator_Changed()
    {
        // arrange
        await AddUser(roleIds: [_administratorRoleId]);
        var userId = await AddUser();

        // act and assert
        (await GiveRole(_administrator, userId, _administratorRoleId)).IsSuccess.Should().BeTrue();
        (await GetRoleIds(userId)).Should().Equal(_administratorRoleId);
        (await TakeRole(_administrator, userId, _administratorRoleId)).IsSuccess.Should().BeTrue();
        (await GetRoleIds(userId)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task RemoveRole_OtherAdministratorsCantSignIn_ConflictErrorAndAdministratorKept(bool otherIsActive, bool otherHasLogin)
    {
        // arrange
        var userId = await AddUser(roleIds: [_administratorRoleId]);
        await AddUser(roleIds: [_administratorRoleId], isActive: otherIsActive, hasLogin: otherHasLogin);
        await AddUser(); // not an administrator

        // act
        var result = await TakeRole(_administrator, userId, _administratorRoleId);

        // assert
        result.Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.LastAdministrator);
        (await GetRoleIds(userId)).Should().Equal(_administratorRoleId);
    }

    [Fact]
    public async Task RemoveRole_UserHasRole_OnlyThatOneRemovedEvenIfCallerMissesItsPermissions()
    {
        // arrange
        var (roleId, otherRoleId) = (await AddRole("role", Permissions.Users.Create), await AddRole("other"));
        var userId = await AddUser(roleIds: [roleId, otherRoleId]);

        // act
        var first = await TakeRole(NewCaller(Permissions.Users.ManageAccess), userId, roleId);
        var second = await TakeRole(NewCaller(Permissions.Users.ManageAccess), userId, roleId); // no change

        // assert
        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        (await GetRoleIds(userId)).Should().Equal(otherRoleId);
    }

    [Fact]
    public async Task AddPermission_CallerHasPermission_AddedOnce()
    {
        // arrange
        var userId = await AddUser();

        // act
        var first = await GivePermission(NewCaller(Permissions.Users.Read), userId, Permissions.Users.Read);
        var second = await GivePermission(NewCaller(Permissions.Users.Read), userId, Permissions.Users.Read);

        // assert
        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        (await GetDirectPermissions(userId)).Should().Equal(Permissions.Users.Read);
    }

    [Fact]
    public async Task AddPermission_CallerDoesNotHavePermission_PermissionRequiredErrorAndNotAdded()
    {
        var userId = await AddUser();
        (await GivePermission(NewCaller(Permissions.Users.ManageAccess), userId, Permissions.Users.Create)).Error.Should().BeOfType<PermissionRequiredError>();
        (await GetDirectPermissions(userId)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("Users.Read")] // compared exactly
    public async Task AddPermission_UnknownPermission_NotFoundError(string permission) => (await GivePermission(_administrator, await AddUser(), permission)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Permission);

    [Fact]
    public async Task RemovePermission_GivenDirectly_OnlyRequestedOnesRemoved()
    {
        // arrange
        var userId = await AddUser(permissions: [Permissions.Users.Read, Permissions.Users.Create, "no-longer.exists"]);

        // act and assert
        (await TakePermission(userId, Permissions.Users.Read)).IsSuccess.Should().BeTrue();
        (await TakePermission(userId, Permissions.Users.Read)).IsSuccess.Should().BeTrue(); // no change
        (await TakePermission(userId, "no-longer.exists")).IsSuccess.Should().BeTrue();
        (await GetDirectPermissions(userId)).Should().Equal(Permissions.Users.Create);
    }

    // the order of the checks decides which answer someone gets when two of them fail
    [Fact]
    public async Task AddPermission_TwoErrorsAtOnce_UnknownPermissionThenMissingPermissionThenUnknownUser()
    {
        var unknownUserId = Guid.CreateVersion7();
        (await GivePermission(NewCaller(), unknownUserId, "unknown")).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Permission);
        (await GivePermission(NewCaller(), unknownUserId, Permissions.Users.Read)).Error.Should().BeOfType<PermissionRequiredError>();
    }

    [Fact]
    public async Task AddRole_TwoErrorsAtOnce_UnknownUserThenUnknownRoleThenMissingPermission()
    {
        // arrange
        var roleId = await AddRole("role", Permissions.Users.Read);
        var unknownId = Guid.CreateVersion7();

        // act and assert
        foreach (var id in new[] { unknownId, roleId, _administratorRoleId })
            (await GiveRole(NewCaller(), unknownId, id)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.User);
        (await GiveRole(NewCaller(), await AddUser(), unknownId)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Role);
    }

    [Fact]
    public async Task RemoveRole_TwoErrorsAtOnce_UnknownUserThenNotAnAdministratorThenLastAdministrator()
    {
        var administratorId = await AddUser(roleIds: [_administratorRoleId]); // the only one
        (await TakeRole(_everyPermissionButNotAdministrator, Guid.CreateVersion7(), _administratorRoleId)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.User);
        (await TakeRole(_everyPermissionButNotAdministrator, administratorId, _administratorRoleId)).Error.Should().BeOfType<PermissionRequiredError>();
        (await GetRoleIds(administratorId)).Should().Equal(_administratorRoleId);
    }

    // otherwise a success would tell someone who may not see the access of users what a user has
    [Fact]
    public async Task AddRoleAndPermission_AlreadyThereButCallerMayNotGiveIt_PermissionRequiredError()
    {
        // arrange
        var roleId = await AddRole("role", Permissions.Users.Create);
        var userId = await AddUser(roleIds: [roleId, _administratorRoleId], permissions: [Permissions.Users.Create]);
        var caller = NewCaller(Permissions.Users.ManageAccess);

        // act and assert
        (await GivePermission(caller, userId, Permissions.Users.Create)).Error.Should().BeOfType<PermissionRequiredError>();
        (await GiveRole(caller, userId, roleId)).Error.Should().BeOfType<PermissionRequiredError>();
        (await GiveRole(_everyPermissionButNotAdministrator, userId, _administratorRoleId)).Error.Should().BeOfType<PermissionRequiredError>();
    }

    [Fact]
    public async Task RemoveRole_AdministratorFromUserWithoutIt_OnlyAdministratorGetsSuccess()
    {
        var userId = await AddUser(); // there is no administrator who can sign in, which doesn't matter here
        (await TakeRole(_everyPermissionButNotAdministrator, userId, _administratorRoleId)).Error.Should().BeOfType<PermissionRequiredError>();
        (await TakeRole(_administrator, userId, _administratorRoleId)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task RemoveRoleAndPermission_UnknownOnes_Success()
    {
        var userId = await AddUser();
        (await TakeRole(NewCaller(), userId, Guid.CreateVersion7())).IsSuccess.Should().BeTrue();
        (await TakePermission(userId, "unknown")).IsSuccess.Should().BeTrue();
    }

    // simulates a concurrent request making the same change after the check but before saving
    [Fact]
    public async Task AddRoleAndPermission_UniqueConstraintViolatedOnSave_Success()
    {
        // arrange
        var user = new User { PersonId = Guid.CreateVersion7(), Id = Guid.CreateVersion7(), Username = "username" };
        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.Setup(x => x.Users).ReturnsDbSet([user]);
        dbContext.Setup(x => x.Roles).ReturnsDbSet([SystemRoles.Administrator.ToEntity()]);
        dbContext.Setup(x => x.UserRoles).ReturnsDbSet([]);
        dbContext.Setup(x => x.UserPermissions).ReturnsDbSet([]);
        dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new UniqueConstraintException("unique constraint violated"));

        // act and assert
        (await GiveRole(_administrator, user.Id, _administratorRoleId, dbContext.Object)).IsSuccess.Should().BeTrue();
        (await GivePermission(_administrator, user.Id, Permissions.Users.Read, dbContext.Object)).IsSuccess.Should().BeTrue();
    }

    #region helpers
    private static CurrentUser NewCaller(params string[] permissions) => new(Id: Guid.CreateVersion7(), Username: "caller", Permissions: permissions.ToHashSet());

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

    private Task<List<string>> GetDirectPermissions(Guid userId) => DbContext.UserPermissions.Where(x => x.UserId == userId).Select(x => x.Permission).ToListAsync(TestContext.Current.CancellationToken);
    private Task<List<Guid>> GetRoleIds(Guid userId) => DbContext.UserRoles.Where(x => x.UserId == userId).Select(x => x.RoleId).ToListAsync(TestContext.Current.CancellationToken);

    private Task<Result<UserAccessModel>> Get(Guid userId)
        => new GetUserAccessRequestHandler(DbContext).Handle(new GetUserAccessRequest { UserId = userId }, TestContext.Current.CancellationToken);

    private Task<Result<Success>> GivePermission(CurrentUser caller, Guid userId, string permission, IApplicationDbContext? dbContext = null)
        => new AddUserPermissionRequestHandler(NullLogger<AddUserPermissionRequestHandler>.Instance, dbContext ?? DbContext).Handle(new AddUserPermissionRequest { CurrentUser = caller, Permission = permission, UserId = userId }, TestContext.Current.CancellationToken);

    private Task<Result<Success>> GiveRole(CurrentUser caller, Guid userId, Guid roleId, IApplicationDbContext? dbContext = null)
        => new AddUserRoleRequestHandler(NullLogger<AddUserRoleRequestHandler>.Instance, dbContext ?? DbContext).Handle(new AddUserRoleRequest { CurrentUser = caller, RoleId = roleId, UserId = userId }, TestContext.Current.CancellationToken);

    private Task<Result<Success>> TakePermission(Guid userId, string permission)
        => new RemoveUserPermissionRequestHandler(NullLogger<RemoveUserPermissionRequestHandler>.Instance, DbContext).Handle(new RemoveUserPermissionRequest { CurrentUser = TestCallers.Nobody, Permission = permission, UserId = userId }, TestContext.Current.CancellationToken);

    private Task<Result<Success>> TakeRole(CurrentUser caller, Guid userId, Guid roleId)
        => new RemoveUserRoleRequestHandler(NullLogger<RemoveUserRoleRequestHandler>.Instance, DbContext).Handle(new RemoveUserRoleRequest { CurrentUser = caller, RoleId = roleId, UserId = userId }, TestContext.Current.CancellationToken);
    #endregion
}
