using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Roles.AddPermission;
using Desic.Application.Roles.Create;
using Desic.Application.Roles.Delete;
using Desic.Application.Roles.RemovePermission;
using Desic.Application.Roles.Update;
using Desic.Application.Users.Access.AddPermission;
using Desic.Application.Users.Access.AddRole;
using Desic.Application.Users.Access.RemovePermission;
using Desic.Application.Users.Access.RemoveRole;
using Desic.Application.Users.Current;
using Desic.Application.Users.Delete;
using Desic.Application.Users.Disable;
using Desic.Application.Users.Enable;
using Desic.Application.Users.Update;
using Desic.Domain.Authorization;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Desic.Domain.UserPermissions;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Desic.Application.Tests.Unit.Authorization;

// someone who keeps changing access or names can make the requests of others fail, so the log has to say who it is (see Permissions in docs/users-and-permissions.md)
// the requests that change several at once are in their own tests
public class ChangesOfAccessAreLoggedTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private static readonly CurrentUser _caller = new(Id: Guid.CreateVersion7(), Username: "caller", Permissions: Permissions.All) { IsAdministrator = true };

    public ChangesOfAccessAreLoggedTests() : base(o => new(o)) { }

    [Theory]
    [InlineData("add role", LogEvents.AddUserRole, "Role {role} given to user {user}")]
    [InlineData("remove role", LogEvents.RemoveUserRole, "Role {role} taken away from user {user}")]
    [InlineData("add permission", LogEvents.AddUserPermission, "Permission people.read given to user {user}")]
    [InlineData("remove permission", LogEvents.RemoveUserPermission, "Permission people.read taken away from user {user}")]
    [InlineData("update user", LogEvents.UpdateUser, "User {user} updated")]
    [InlineData("disable user", LogEvents.DisableUser, "User {user} disabled")]
    [InlineData("enable user", LogEvents.EnableUser, "User {user} enabled")]
    [InlineData("delete user", LogEvents.DeleteUser, "User {user} deleted")]
    [InlineData("create role", LogEvents.CreateRole, "Role {new} created")]
    [InlineData("rename role", LogEvents.UpdateRole, "Role {role} renamed from 'role' to 'new'")]
    [InlineData("delete role", LogEvents.DeleteRole, "Role {role} deleted")]
    [InlineData("add permission to role", LogEvents.AddRolePermission, "Permission people.read added to role {role}")]
    [InlineData("remove permission from role", LogEvents.RemoveRolePermission, "Permission people.read removed from role {role}")]
    public async Task Handle_Changed_LogsWhatAndByWhom(string change, int eventId, string message)
    {
        // arrange
        var role = new Role { Id = DbContext.CreateSequentialGuid(), Name = "role", Version = Guid.CreateVersion7() };
        var user = new User { Id = DbContext.CreateSequentialGuid(), IsActive = change != "enable user", PersonId = Guid.CreateVersion7(), Username = "user", Version = Guid.CreateVersion7() };
        var (roleId, userId) = (role.Id, user.Id);
        DbContext.AddRange(role, user);
        if (change == "remove role") DbContext.UserRoles.Add(new UserRole { Id = DbContext.CreateSequentialGuid(), RoleId = roleId, UserId = userId });
        if (change == "remove permission") DbContext.UserPermissions.Add(new UserPermission { Id = DbContext.CreateSequentialGuid(), Permission = Permissions.People.Read, UserId = userId });
        if (change == "remove permission from role") DbContext.RolePermissions.Add(new RolePermission { Id = DbContext.CreateSequentialGuid(), Permission = Permissions.People.Read, RoleId = roleId });
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DbContext.ChangeTracker.Clear();
        var collector = new FakeLogCollector();
        FakeLogger<T> Logger<T>() => new(collector);
        var ct = TestContext.Current.CancellationToken;

        // act
        var isSuccess = change switch
        {
            "add role" => (await new AddUserRoleRequestHandler(Logger<AddUserRoleRequestHandler>(), DbContext).Handle(new AddUserRoleRequest { CurrentUser = _caller, RoleId = roleId, UserId = userId }, ct)).IsSuccess,
            "remove role" => (await new RemoveUserRoleRequestHandler(Logger<RemoveUserRoleRequestHandler>(), DbContext).Handle(new RemoveUserRoleRequest { CurrentUser = _caller, RoleId = roleId, UserId = userId }, ct)).IsSuccess,
            "add permission" => (await new AddUserPermissionRequestHandler(Logger<AddUserPermissionRequestHandler>(), DbContext).Handle(new AddUserPermissionRequest { CurrentUser = _caller, Permission = Permissions.People.Read, UserId = userId }, ct)).IsSuccess,
            "remove permission" => (await new RemoveUserPermissionRequestHandler(Logger<RemoveUserPermissionRequestHandler>(), DbContext).Handle(new RemoveUserPermissionRequest { CurrentUser = _caller, Permission = Permissions.People.Read, UserId = userId }, ct)).IsSuccess,
            "update user" => (await new UpdateUserRequestHandler(Logger<UpdateUserRequestHandler>(), DbContext).Handle(new UpdateUserRequest { CurrentUser = _caller, Id = userId, Model = new UpdateUser { Username = "new" }, Version = user.Version }, ct)).IsSuccess,
            "disable user" => (await new DisableUserRequestHandler(Logger<DisableUserRequestHandler>(), DbContext).Handle(new DisableUserRequest { CurrentUser = _caller, Id = userId }, ct)).IsSuccess,
            "enable user" => (await new EnableUserRequestHandler(Logger<EnableUserRequestHandler>(), DbContext).Handle(new EnableUserRequest { CurrentUser = _caller, Id = userId }, ct)).IsSuccess,
            "delete user" => (await new DeleteUserRequestHandler(Logger<DeleteUserRequestHandler>(), DbContext).Handle(new DeleteUserRequest { CurrentUser = _caller, Id = userId }, ct)).IsSuccess,
            "create role" => (await new CreateRoleRequestHandler(Logger<CreateRoleRequestHandler>(), DbContext).Handle(new CreateRoleRequest { CurrentUser = _caller, Model = new CreateRole { Name = "new" } }, ct)).IsSuccess,
            "rename role" => (await new UpdateRoleRequestHandler(Logger<UpdateRoleRequestHandler>(), DbContext).Handle(new UpdateRoleRequest { CurrentUser = _caller, Id = roleId, Model = new UpdateRole { Name = "new" }, Version = role.Version }, ct)).IsSuccess,
            "delete role" => (await new DeleteRoleRequestHandler(Logger<DeleteRoleRequestHandler>(), DbContext).Handle(new DeleteRoleRequest { CurrentUser = _caller, Id = roleId }, ct)).IsSuccess,
            "add permission to role" => (await new AddRolePermissionRequestHandler(Logger<AddRolePermissionRequestHandler>(), DbContext).Handle(new AddRolePermissionRequest { CurrentUser = _caller, Permission = Permissions.People.Read, RoleId = roleId }, ct)).IsSuccess,
            _ => (await new RemoveRolePermissionRequestHandler(Logger<RemoveRolePermissionRequestHandler>(), DbContext).Handle(new RemoveRolePermissionRequest { CurrentUser = _caller, Permission = Permissions.People.Read, RoleId = roleId }, ct)).IsSuccess,
        };

        // assert
        isSuccess.Should().BeTrue();
        var newId = DbContext.Roles.Where(x => x.Name == "new").Select(x => x.Id).FirstOrDefault();
        var expected = message.Replace("{role}", $"{roleId}", StringComparison.Ordinal).Replace("{user}", $"{userId}", StringComparison.Ordinal).Replace("{new}", $"{newId}", StringComparison.Ordinal);
        var logged = collector.GetSnapshot().Should().ContainSingle().Which;
        (logged.Level, logged.Id.Id, logged.Message).Should().Be((LogLevel.Information, eventId, $"{expected} by user {_caller.Id}"));
    }
}
