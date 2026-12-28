using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Roles.AddPermission;
using Desic.Application.Roles.Create;
using Desic.Application.Roles.Delete;
using Desic.Application.Roles.Get;
using Desic.Application.Roles.RemovePermission;
using Desic.Application.Roles.Update;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Desic.Shared.Extensions;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.Roles;

// note: removed entities are really deleted here because soft deleting them is up to Infrastructure (see the integration tests)
public class RoleRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private static readonly Guid _callerId = Guid.CreateVersion7();
    private static readonly Guid _unknownId = Guid.CreateVersion7();

    public RoleRequestHandlerTests() : base(o => new(o)) { }

    [Fact]
    public async Task Get_RoleWithPermissions_OrderedPermissionsWithoutUnknownOnes()
    {
        // arrange
        var role = await AddRole("role", Permissions.Users.Read, "no-longer.exists", Permissions.Countries.Read);
        await AddRole("other", Permissions.Roles.Manage);

        // act
        var result = await Get(role.Id);

        // assert
        result.Value.Id.Should().Be(role.Id);
        result.Value.IsSystem.Should().BeFalse();
        result.Value.Name.Should().Be("role");
        result.Value.Permissions.Should().Equal(Permissions.Countries.Read, Permissions.Users.Read);
    }

    [Fact]
    public async Task Get_Administrator_SystemRoleWithAllPermissions()
    {
        // arrange
        await AddAdministratorRole();

        // act
        var result = await Get(SystemRoles.Administrator.Id);

        // assert
        result.Value.IsSystem.Should().BeTrue();
        result.Value.Permissions.Should().BeEquivalentTo(Permissions.All);
    }

    [Fact]
    public async Task Get_UnknownRole_NotFoundError() => (await Get(_unknownId)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Role);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Create_NewName_RoleAddedAndModelOnlyReturnedIfRequested(bool returnRepresentation)
    {
        // act
        var result = await Create("role", returnRepresentation);

        // assert
        var role = await DbContext.Roles.SingleAsync(TestContext.Current.CancellationToken);
        role.Name.Should().Be("role");
        result.Value.Id.Should().Be(role.Id);
        if (returnRepresentation) result.Value.Model!.Permissions.Should().BeEmpty();
        else result.Value.Model.Should().BeNull();
    }

    [Fact]
    public async Task Create_ExistingName_ConflictError()
    {
        await AddRole("role");
        (await Create("role")).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.RoleNameExists);
    }

    [Theory]
    [InlineData("a", true)]
    [InlineData("User manager", true)]
    [InlineData("", false)]
    [InlineData(" ", false)]
    [InlineData(" role", false)]
    [InlineData("role ", false)]
    [InlineData("role\u200B", false)] // invisible, so it would look the same as another role
    [InlineData("\u202Eelor", false)] // changes the direction of the text, so it is shown as "role"
    [InlineData(null, false)]
    public void CreateAndUpdateValidator_Name_ExpectedValidity(string? name, bool expected)
    {
        new CreateRoleRequestValidator().Validate(new CreateRoleRequest { CurrentUser = TestCallers.Nobody, Model = new CreateRole { Name = name! } }).IsValid.Should().Be(expected);
        new UpdateRoleRequestValidator().Validate(NewUpdateRequest(_unknownId, name!)).IsValid.Should().Be(expected);
    }

    [Theory]
    [InlineData(Role.MaxLengthName, true)]
    [InlineData(Role.MaxLengthName + 1, false)]
    public void CreateAndUpdateValidator_NameLength_ExpectedValidityKeyedByName(int length, bool expected)
    {
        var name = new string('a', length);
        var create = new CreateRoleRequestValidator().Validate(new CreateRoleRequest { CurrentUser = TestCallers.Nobody, Model = new CreateRole { Name = name } });
        var update = new UpdateRoleRequestValidator().Validate(NewUpdateRequest(_unknownId, name));
        (create.IsValid, update.IsValid).Should().Be((expected, expected));
        create.Errors.Concat(update.Errors).Should().AllSatisfy(x => x.PropertyName.Should().Be("Name"));
    }

    [Fact]
    public async Task Update_CallerHasPermissionsOfRole_RenamedAndLoggedWithBothNames()
    {
        // arrange
        var role = await AddRole("old", Permissions.Users.Read, "no-longer.exists"); // nobody can have the last one
        var logger = new FakeLogger<UpdateRoleRequestHandler>();

        // act
        var result = await Update(role.Id, "new", callerPermissions: [Permissions.Users.Read], logger: logger);

        // assert
        result.Value.Name.Should().Be("new");
        result.Value.Permissions.Should().Equal(Permissions.Users.Read);
        (await DbContext.Roles.SingleAsync(TestContext.Current.CancellationToken)).Name.Should().Be("new");
        logger.LogMessageExists($"^Role {role.Id} renamed from 'old' to 'new' by user {_callerId}$", LogEvents.UpdateRole, LogLevel.Information).Should().BeTrue();
    }

    [Fact]
    public async Task Update_SameName_SuccessAndNotLoggedAsRenamed()
    {
        var role = await AddRole("old");
        var logger = new FakeLogger<UpdateRoleRequestHandler>();

        (await Update(role.Id, "old", logger: logger)).Value.Name.Should().Be("old");

        logger.Collector.Count.Should().Be(0);
    }

    // people choose a role by its name
    [Fact]
    public async Task Update_CallerDoesNotHaveAllPermissionsOfRole_PermissionRequiredErrorWithMissingOnesAndNotChanged()
    {
        // arrange
        var role = await AddRole("old", Permissions.Users.Read, Permissions.Users.Delete, Permissions.Users.Create);

        // act: also with an outdated version, because loading the role again wouldn't help
        var result = await Update(role.Id, "new", callerPermissions: [Permissions.Roles.Manage, Permissions.Roles.Read, Permissions.Users.Read], version: 1.ToGuid());

        // assert
        result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().EndWith($"missing: {Permissions.Users.Create}, {Permissions.Users.Delete}");
        (await DbContext.Roles.SingleAsync(TestContext.Current.CancellationToken)).Name.Should().Be("old");
    }

    [Fact]
    public async Task Update_OtherVersion_VersionMismatchErrorAndNotChanged()
    {
        var role = await AddRole("old");
        (await Update(role.Id, "new", version: 1.ToGuid())).Error.Should().BeOfType<VersionMismatchError>();
        (await DbContext.Roles.SingleAsync(TestContext.Current.CancellationToken)).Name.Should().Be("old");
    }

    [Fact]
    public async Task Update_NameOfOtherRoleOrOwnName_OnlyOwnNameAllowed()
    {
        var role = await AddRole("role");
        await AddRole("other");
        (await Update(role.Id, "other")).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.RoleNameExists);
        (await Update(role.Id, "role")).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Delete_RoleWithoutUsers_Removed()
    {
        // arrange
        var role = await AddRole("role", Permissions.Users.Read);

        // act
        var result = await Delete(role.Id);

        // assert
        result.IsSuccess.Should().BeTrue();
        (await DbContext.Roles.AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Delete_RoleWithUser_ConflictErrorAndRoleKept()
    {
        // arrange
        var role = await AddRole("role");
        var user = new User { PersonId = Guid.CreateVersion7(), Id = DbContext.CreateSequentialGuid(), Username = "username", IsActive = false }; // could be enabled again
        DbContext.Users.Add(user);
        DbContext.UserRoles.Add(new UserRole { Id = DbContext.CreateSequentialGuid(), RoleId = role.Id, UserId = user.Id });
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act
        var result = await Delete(role.Id);

        // assert
        result.Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.RoleInUse);
        (await DbContext.Roles.AnyAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
    }

    [Fact]
    public async Task AddPermission_CallerHasPermission_AddedOnce()
    {
        // arrange
        var role = await AddRole("role");

        // act
        var first = await AddPermission(role.Id, Permissions.Users.Read, callerPermissions: [Permissions.Users.Read]);
        var second = await AddPermission(role.Id, Permissions.Users.Read, callerPermissions: [Permissions.Users.Read]);

        // assert
        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        var rolePermission = await DbContext.RolePermissions.SingleAsync(TestContext.Current.CancellationToken);
        (rolePermission.RoleId, rolePermission.Permission).Should().Be((role.Id, Permissions.Users.Read));
    }

    [Fact]
    public async Task AddPermission_CallerDoesNotHavePermission_PermissionRequiredErrorAndNotAdded()
    {
        // arrange
        var role = await AddRole("role");

        // act
        var result = await AddPermission(role.Id, Permissions.Users.Create, callerPermissions: [Permissions.Roles.Manage, Permissions.Users.Read]);

        // assert
        result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().Contain(Permissions.Users.Create);
        (await DbContext.RolePermissions.AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("Users.Read")] // compared exactly
    public async Task AddPermission_UnknownPermission_NotFoundError(string permission)
    {
        var role = await AddRole("role");
        (await AddPermission(role.Id, permission, [.. Permissions.All])).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Permission);
    }

    [Fact]
    public async Task RemovePermission_RoleHasPermission_OnlyThatOneRemoved()
    {
        // arrange
        var role = await AddRole("role", Permissions.Users.Read, Permissions.Users.Create);
        var other = await AddRole("other", Permissions.Users.Read);

        // act
        var result = await RemovePermission(role.Id, Permissions.Users.Read);

        // assert
        result.IsSuccess.Should().BeTrue();
        var remaining = await DbContext.RolePermissions.Select(x => new { x.RoleId, x.Permission }).ToListAsync(TestContext.Current.CancellationToken);
        remaining.Should().BeEquivalentTo([new { RoleId = role.Id, Permission = Permissions.Users.Create }, new { RoleId = other.Id, Permission = Permissions.Users.Read }]);
    }

    [Fact]
    public async Task RemovePermission_PermissionThatNoLongerExists_Removed()
    {
        var role = await AddRole("role", "no-longer.exists");
        (await RemovePermission(role.Id, "no-longer.exists")).IsSuccess.Should().BeTrue();
        (await DbContext.RolePermissions.AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task RemovePermission_RoleDoesNotHavePermission_Success()
    {
        var role = await AddRole("role");
        (await RemovePermission(role.Id, Permissions.Users.Read)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Change_UnknownRole_NotFoundError()
    {
        (await Delete(_unknownId)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Role);
        (await Update(_unknownId, "new")).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Role);
        (await AddPermission(_unknownId, Permissions.Users.Read, [Permissions.Users.Read])).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Role);
        (await RemovePermission(_unknownId, Permissions.Users.Read)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Role);
    }

    [Fact]
    public async Task Change_Administrator_ConflictError()
    {
        await AddAdministratorRole();
        (await Delete(SystemRoles.Administrator.Id)).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.SystemRole);
        (await Update(SystemRoles.Administrator.Id, "new", callerPermissions: [.. Permissions.All])).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.SystemRole);
        (await AddPermission(SystemRoles.Administrator.Id, Permissions.Users.Read, [Permissions.Users.Read])).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.SystemRole);
        (await RemovePermission(SystemRoles.Administrator.Id, Permissions.Users.Read)).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.SystemRole);
    }

    // the order of the checks decides which answer someone gets when two of them fail
    [Fact]
    public async Task AddPermission_TwoErrorsAtOnce_UnknownPermissionThenMissingPermissionThenUnknownOrSystemRole()
    {
        await AddAdministratorRole();
        foreach (var id in new[] { _unknownId, SystemRoles.Administrator.Id })
        {
            (await AddPermission(id, "unknown", callerPermissions: [])).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Permission);
            (await AddPermission(id, Permissions.Users.Read, callerPermissions: [])).Error.Should().BeOfType<PermissionRequiredError>();
        }
    }

    [Fact]
    public async Task AddPermission_AlreadyThereButCallerDoesNotHaveIt_PermissionRequiredError()
    {
        var role = await AddRole("role", Permissions.Users.Create);
        (await AddPermission(role.Id, Permissions.Users.Create, callerPermissions: [Permissions.Roles.Manage])).Error.Should().BeOfType<PermissionRequiredError>();
    }

    [Fact]
    public async Task RemovePermission_UnknownPermission_NotFoundOrConflictOnlyBecauseOfRole()
    {
        await AddAdministratorRole();
        (await RemovePermission(_unknownId, "unknown")).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Role);
        (await RemovePermission(SystemRoles.Administrator.Id, "unknown")).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.SystemRole);
        (await RemovePermission((await AddRole("role")).Id, "unknown")).IsSuccess.Should().BeTrue();
    }

    // simulates a concurrent request changing the role after it was loaded but before saving
    [Fact]
    public async Task DeleteAndUpdate_ChangedByConcurrentRequestBeforeSaving_ConflictErrorAndVersionMismatchError()
    {
        // arrange
        var role = new Role { Id = Guid.CreateVersion7(), Name = "role" };
        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.Setup(x => x.Roles).ReturnsDbSet([role]);
        dbContext.Setup(x => x.RolePermissions).ReturnsDbSet([]);
        dbContext.Setup(x => x.UserRoles).ReturnsDbSet([]);
        dbContext.Setup(x => x.Users).ReturnsDbSet([]);
        dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new DbUpdateConcurrencyException());

        // act
        var delete = await Delete(role.Id, dbContext.Object);
        var update = await Update(role.Id, "new", dbContext: dbContext.Object);

        // assert
        delete.Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.ChangedConcurrently);
        update.Error.Should().BeOfType<VersionMismatchError>();
    }

    [Theory]
    [InlineData(9, true)]
    [InlineData(10, false)]
    public async Task AddAndRemovePermission_RoleChangedByConcurrentRequestsBeforeSaving_TriedAgainUntilTenthTime(int failures, bool succeeds)
    {
        // arrange
        var role = new Role { Id = Guid.CreateVersion7(), Name = "role" };
        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.Setup(x => x.Roles).ReturnsDbSet([role]);
        dbContext.Setup(x => x.RolePermissions).ReturnsDbSet([new RolePermission { Id = Guid.CreateVersion7(), Permission = Permissions.Users.Create, RoleId = role.Id }]);
        var saves = 0;
        dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(() => ++saves <= failures ? throw new DbUpdateConcurrencyException() : Task.FromResult(1));

        foreach (var change in new[] { () => AddPermission(role.Id, Permissions.Users.Read, [Permissions.Users.Read], dbContext.Object), () => RemovePermission(role.Id, Permissions.Users.Create, dbContext.Object) })
        {
            saves = 0;
            dbContext.Invocations.Clear();

            // act
            var result = await change();

            // assert
            result.IsSuccess.Should().Be(succeeds);
            if (!succeeds) result.Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.ChangedConcurrently);
            saves.Should().Be(10);
            dbContext.Verify(x => x.ClearChangeTracker(), Times.Exactly(failures)); // otherwise the next attempt saves the records of the previous one too
        }
    }

    // simulates a concurrent request making the same change after the check but before saving
    [Fact]
    public async Task CreateUpdateAndAddPermission_UniqueConstraintViolatedOnSave_ConflictErrorsAndSuccess()
    {
        // arrange
        var role = new Role { Id = Guid.CreateVersion7(), Name = "role" };
        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.Setup(x => x.Roles).ReturnsDbSet([role]);
        dbContext.Setup(x => x.RolePermissions).ReturnsDbSet([]);
        dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new UniqueConstraintException("unique constraint violated"));

        // act
        var create = await Create("new", dbContext: dbContext.Object);
        var update = await Update(role.Id, "new", dbContext: dbContext.Object);
        var addPermission = await AddPermission(role.Id, Permissions.Users.Read, [Permissions.Users.Read], dbContext.Object);

        // assert
        create.Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.RoleNameExists);
        update.Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.RoleNameExists);
        addPermission.IsSuccess.Should().BeTrue(); // the role has the permission, as requested
    }

    #region helpers
    private async Task AddAdministratorRole()
    {
        DbContext.Roles.Add(SystemRoles.Administrator.ToEntity());
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<Role> AddRole(string name, params string[] permissions)
    {
        var role = new Role { Id = DbContext.CreateSequentialGuid(), Name = name };
        DbContext.Roles.Add(role);
        DbContext.RolePermissions.AddRange(permissions.Select(x => new RolePermission { Id = DbContext.CreateSequentialGuid(), Permission = x, RoleId = role.Id }));
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return role;
    }

    private Task<Result<Success>> AddPermission(Guid roleId, string permission, string[] callerPermissions, IApplicationDbContext? dbContext = null)
        => new AddRolePermissionRequestHandler(NullLogger<AddRolePermissionRequestHandler>.Instance, dbContext ?? DbContext).Handle(new AddRolePermissionRequest
        {
            CurrentUser = new CurrentUser(Id: Guid.CreateVersion7(), Username: "caller", Permissions: callerPermissions.ToHashSet()),
            Permission = permission,
            RoleId = roleId,
        }, TestContext.Current.CancellationToken);

    private Task<Result<CreateRoleResult>> Create(string name, bool returnRepresentation = false, IApplicationDbContext? dbContext = null)
        => new CreateRoleRequestHandler(NullLogger<CreateRoleRequestHandler>.Instance, dbContext ?? DbContext).Handle(new CreateRoleRequest { CurrentUser = TestCallers.Nobody, Model = new CreateRole { Name = name }, ReturnRepresentation = returnRepresentation }, TestContext.Current.CancellationToken);

    private Task<Result<Success>> Delete(Guid id, IApplicationDbContext? dbContext = null)
        => new DeleteRoleRequestHandler(NullLogger<DeleteRoleRequestHandler>.Instance, dbContext ?? DbContext).Handle(new DeleteRoleRequest { CurrentUser = TestCallers.Nobody, Id = id }, TestContext.Current.CancellationToken);

    private Task<Result<Application.Roles.RoleModel>> Get(Guid id)
        => new GetRoleByIdRequestHandler(NullLogger<GetRoleByIdRequestHandler>.Instance, DbContext).Handle(new GetRoleByIdRequest { CurrentUser = TestCallers.Nobody, Id = id }, TestContext.Current.CancellationToken);

    private Task<Result<Success>> RemovePermission(Guid roleId, string permission, IApplicationDbContext? dbContext = null)
        => new RemoveRolePermissionRequestHandler(NullLogger<RemoveRolePermissionRequestHandler>.Instance, dbContext ?? DbContext).Handle(new RemoveRolePermissionRequest { CurrentUser = TestCallers.Nobody, Permission = permission, RoleId = roleId }, TestContext.Current.CancellationToken);

    private Task<Result<Application.Roles.RoleModel>> Update(Guid id, string name, string[]? callerPermissions = null, Guid version = default, ILogger<UpdateRoleRequestHandler>? logger = null, IApplicationDbContext? dbContext = null)
        => new UpdateRoleRequestHandler(logger ?? NullLogger<UpdateRoleRequestHandler>.Instance, dbContext ?? DbContext).Handle(NewUpdateRequest(id, name, callerPermissions, version), TestContext.Current.CancellationToken);

    // roles have the default version here, because giving them another one is up to Infrastructure
    private static UpdateRoleRequest NewUpdateRequest(Guid id, string name, string[]? callerPermissions = null, Guid version = default) => new()
    {
        CurrentUser = new CurrentUser(Id: _callerId, Username: "caller", Permissions: (callerPermissions ?? []).ToHashSet()),
        Id = id,
        Model = new UpdateRole { Name = name },
        Version = version,
    };
    #endregion
}
