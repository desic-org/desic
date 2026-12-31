using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Roles.AddPermission;
using Desic.Application.Roles.Create;
using Desic.Application.Users.Access;
using Desic.Application.Users.Access.AddPermission;
using Desic.Application.Users.Access.AddRole;
using Desic.Application.Users.Access.Get;
using Desic.Application.Users.Access.RemovePermission;
using Desic.Application.Users.Access.RemoveRole;
using Desic.Application.Users.Create;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Domain.UserIdentities;
using Desic.Domain.UserPermissions;
using Desic.Domain.UserRoles;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Testing;

namespace Desic.Application.Tests.Integration.Users.Access;

public class UserAccessRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly CurrentUser _administrator = new(Id: TestUsers.User01Active.Id, Username: TestUsers.User01Active.Username, Permissions: Permissions.All) { IsAdministrator = true };

    [Fact]
    public async Task Send_RoleAndPermissionGivenTakenAwayAndGivenAgain_CurrentAccessReturnedAndHistoryKept()
    {
        // arrange
        var userId = TestUsers.User04Active.Id;
        var roleId = await CreateRole("access-history");
        await Run(x => x.Send(new AddRolePermissionRequest { CurrentUser = _administrator, Permission = Permissions.Countries.Read, RoleId = roleId }, TestContext.Current.CancellationToken));

        // act and assert
        await Give();
        await Give(); // no change
        var access = await GetAccess(userId);
        access.Roles.Should().ContainSingle().Which.Permissions.Should().Equal(Permissions.Countries.Read);
        access.DirectPermissions.Should().Equal(Permissions.Users.Read);
        access.Permissions.Should().Equal(Permissions.Countries.Read, Permissions.Users.Read);
        access.Username.Should().Be(TestUsers.User04Active.Username);

        (await Run(x => x.Send(new RemoveUserRoleRequest { CurrentUser = _administrator, RoleId = roleId, UserId = userId }, TestContext.Current.CancellationToken))).IsSuccess.Should().BeTrue();
        (await Run(x => x.Send(new RemoveUserPermissionRequest { CurrentUser = TestCallers.Nobody, Permission = Permissions.Users.Read, UserId = userId }, TestContext.Current.CancellationToken))).IsSuccess.Should().BeTrue();
        access = await GetAccess(userId);
        access.Roles.Should().BeEmpty();
        access.Permissions.Should().BeEmpty();

        await Give();
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        (await dbContext.UserRoles.IncludingDeletedUnchecked().Where(x => x.UserId == userId).ToListAsync(TestContext.Current.CancellationToken)).Select(x => x.IsDeleted).Should().BeEquivalentTo([true, false]);
        (await dbContext.UserPermissions.IncludingDeletedUnchecked().Where(x => x.UserId == userId).ToListAsync(TestContext.Current.CancellationToken)).Select(x => x.IsDeleted).Should().BeEquivalentTo([true, false]);

        async Task Give()
        {
            (await GiveRole(userId, roleId)).IsSuccess.Should().BeTrue();
            (await Run(x => x.Send(new AddUserPermissionRequest { CurrentUser = _administrator, Permission = Permissions.Users.Read, UserId = userId }, TestContext.Current.CancellationToken))).IsSuccess.Should().BeTrue();
        }
    }

    [Fact]
    public async Task Send_LastAdministratorTakenAway_ConflictErrorUntilAnotherCanSignIn()
    {
        // arrange
        var (userId, otherId) = (TestUsers.User01Active.Id, TestUsers.User05Active.Id);
        (await GiveRole(otherId, SystemRoles.Administrator.Id)).IsSuccess.Should().BeTrue();
        await Change(async x => x.UserRoles.Remove(await x.UserRoles.WhereNotDeleted().SingleAsync(r => r.UserId == otherId, TestContext.Current.CancellationToken)));
        (await TakeAdministrator(otherId)).IsSuccess.Should().BeTrue(); // someone who no longer has the role isn't the last one, also when nobody can sign in as administrator
        await Link(userId);
        (await GiveRole(userId, SystemRoles.Administrator.Id)).IsSuccess.Should().BeTrue();
        (await GiveRole(otherId, SystemRoles.Administrator.Id)).IsSuccess.Should().BeTrue(); // has no login yet

        // act and assert
        (await TakeAdministrator(userId)).Error.Should().BeOfType<ConflictError>();
        await Link(otherId);
        (await TakeAdministrator(userId)).IsSuccess.Should().BeTrue();
        (await TakeAdministrator(otherId)).Error.Should().BeOfType<ConflictError>(); // the role that was taken away (soft deleted) no longer counts
    }

    [Fact]
    public async Task Send_TakenAwaySeveralTimesBefore_SuccessAndNothingChangedOrLogged()
    {
        // arrange
        var userId = await CreateUser("access-taken-away");
        var roleId = await CreateRole("access-taken-away");
        for (var i = 0; i < 2; i++)
        {
            (await GiveRole(userId, roleId)).IsSuccess.Should().BeTrue();
            (await Run(x => x.Send(new AddUserPermissionRequest { CurrentUser = _administrator, Permission = Permissions.Users.Read, UserId = userId }, TestContext.Current.CancellationToken))).IsSuccess.Should().BeTrue();
            await Take(new FakeLogger<RemoveUserRoleRequestHandler>(), new FakeLogger<RemoveUserPermissionRequestHandler>());
        }
        var (roles, permissions) = await Records();
        var (roleLogger, permissionLogger) = (new FakeLogger<RemoveUserRoleRequestHandler>(), new FakeLogger<RemoveUserPermissionRequestHandler>());

        // act
        await Take(roleLogger, permissionLogger);

        // assert
        roles.Select(x => x.IsDeleted).Should().Equal(true, true);
        permissions.Select(x => x.IsDeleted).Should().Equal(true, true);
        var after = await Records();
        after.Roles.Should().BeEquivalentTo(roles);
        after.Permissions.Should().BeEquivalentTo(permissions);
        roleLogger.Collector.Count.Should().Be(0);
        permissionLogger.Collector.Count.Should().Be(0);

        async Task Take(FakeLogger<RemoveUserRoleRequestHandler> roleLogger, FakeLogger<RemoveUserPermissionRequestHandler> permissionLogger)
        {
            await Change(async x => (await new RemoveUserRoleRequestHandler(roleLogger, x).Handle(new RemoveUserRoleRequest { CurrentUser = _administrator, RoleId = roleId, UserId = userId }, TestContext.Current.CancellationToken)).IsSuccess.Should().BeTrue());
            await Change(async x => (await new RemoveUserPermissionRequestHandler(permissionLogger, x).Handle(new RemoveUserPermissionRequest { CurrentUser = TestCallers.Nobody, Permission = Permissions.Users.Read, UserId = userId }, TestContext.Current.CancellationToken)).IsSuccess.Should().BeTrue());
        }

        async Task<(List<UserRole> Roles, List<UserPermission> Permissions)> Records()
        {
            await using var scope = ServiceProvider.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            return (await dbContext.UserRoles.IncludingDeletedUnchecked().Where(x => x.UserId == userId).ToListAsync(TestContext.Current.CancellationToken),
                await dbContext.UserPermissions.IncludingDeletedUnchecked().Where(x => x.UserId == userId).ToListAsync(TestContext.Current.CancellationToken));
        }
    }

    // a role that a user has can't be deleted, but two requests at the same moment can still leave the record of the user
    [Fact]
    public async Task Send_RoleOfUserDeleted_RoleAndItsPermissionsNotShown()
    {
        // arrange
        var userId = await CreateUser("access-deleted-role");
        var roleId = await CreateRole("access-deleted-role");
        await Run(x => x.Send(new AddRolePermissionRequest { CurrentUser = _administrator, Permission = Permissions.Countries.Read, RoleId = roleId }, TestContext.Current.CancellationToken));
        (await GiveRole(userId, roleId)).IsSuccess.Should().BeTrue();
        (await GetAccess(userId)).Permissions.Should().Equal(Permissions.Countries.Read);

        // act
        await Change(async x => x.Roles.Remove(await x.Roles.WhereNotDeleted().SingleAsync(r => r.Id == roleId, TestContext.Current.CancellationToken)));

        // assert
        var access = await GetAccess(userId);
        access.Roles.Should().BeEmpty();
        access.Permissions.Should().BeEmpty();
    }

    [Fact]
    public async Task Send_DeletedUser_NotFoundError()
    {
        (await GiveRole(TestUsers.User03DeletedInactive.Id, SystemRoles.Administrator.Id)).Error.Should().BeOfType<NotFoundError>();
        (await Run(x => x.Send(new GetUserAccessRequest { UserId = TestUsers.User03DeletedInactive.Id }, TestContext.Current.CancellationToken))).Error.Should().BeOfType<NotFoundError>();
    }

    private async Task<UserAccessModel> GetAccess(Guid userId) => (await Run(x => x.Send(new GetUserAccessRequest { UserId = userId }, TestContext.Current.CancellationToken))).Value;
    private Task<Result<Success>> GiveRole(Guid userId, Guid roleId) => Run(x => x.Send(new AddUserRoleRequest { CurrentUser = _administrator, RoleId = roleId, UserId = userId }, TestContext.Current.CancellationToken));
    private Task<Result<Success>> TakeAdministrator(Guid userId) => Run(x => x.Send(new RemoveUserRoleRequest { CurrentUser = _administrator, RoleId = SystemRoles.Administrator.Id, UserId = userId }, TestContext.Current.CancellationToken));

    private async Task<Guid> CreateUser(string username) => (await Run(x => x.Send(new CreateUserRequest { Model = new CreateUser { Username = username } }, TestContext.Current.CancellationToken))).Value.Id;
    private async Task<Guid> CreateRole(string name) => (await Run(x => x.Send(new CreateRoleRequest { CurrentUser = TestCallers.Nobody, Model = new CreateRole { Name = name } }, TestContext.Current.CancellationToken))).Value.Id;

    private Task Link(Guid userId) => Change(x =>
    {
        x.UserIdentities.Add(new UserIdentity { Id = x.CreateSequentialGuid(), Issuer = "https://issuer.test/", Subject = $"{userId}", UserId = userId });
        return Task.CompletedTask;
    });

    private async Task Change(Func<IApplicationDbContext, Task> change)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        await change(dbContext);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    // each request gets its own scope, as in the Api
    private async Task<T> Run<T>(Func<IMediator, Task<T>> send)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await send(scope.ServiceProvider.GetRequiredService<IMediator>());
    }
}
