using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users.Access;
using Desic.Application.Users.Access.AddPermission;
using Desic.Application.Users.Access.AddRole;
using Desic.Application.Users.Access.Change;
using Desic.Application.Users.Access.Get;
using Desic.Application.Users.Access.RemovePermission;
using Desic.Application.Users.Access.RemoveRole;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.Common.Entities;
using Desic.Domain.People;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Desic.Domain.UserPermissions;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Users.Access.Change;

// each test uses its own users and roles, because they share a database
public class ChangeUserAccessRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly string[] _required = [Permissions.Users.ManageAccess, Permissions.Users.ReadAccess];

    [Fact]
    public async Task Send_AllKindsOfChanges_SavedAtTheSameMomentAndHistoryKept()
    {
        // arrange
        var caller = await AddUser("history-caller", isAdministrator: true);
        var (added, removed) = (await AddRole("history-added", Permissions.People.Read), await AddRole("history-removed", Permissions.Labels.Read));
        var userId = (await AddUser("history", [Permissions.Countries.Read], roleIds: [removed])).Id;

        // act
        var result = await Change(caller, userId, new ChangeUserAccess { AddRoleIds = [added], RemoveRoleIds = [removed], AddPermissions = [Permissions.Users.Read], RemovePermissions = [Permissions.Countries.Read] });

        // assert
        result.IsSuccess.Should().BeTrue();
        var access = await GetAccess(userId);
        access.Roles.Should().ContainSingle().Which.Id.Should().Be(added);
        access.DirectPermissions.Should().Equal(Permissions.Users.Read);
        access.Permissions.Should().Equal(Permissions.People.Read, Permissions.Users.Read);

        var roles = await Load(x => x.UserRoles.IncludingDeletedUnchecked().Where(r => r.UserId == userId).ToListAsync(Ct));
        var permissions = await Load(x => x.UserPermissions.IncludingDeletedUnchecked().Where(p => p.UserId == userId).ToListAsync(Ct));
        roles.Select(x => (x.RoleId, x.IsDeleted)).Should().BeEquivalentTo([(removed, true), (added, false)]);
        permissions.Select(x => (x.Permission, x.IsDeleted)).Should().BeEquivalentTo([(Permissions.Countries.Read, true), (Permissions.Users.Read, false)]);
        var records = roles.Concat<SoftDeletableEntity>(permissions).ToList();
        var moments = records.Select(x => x.IsDeleted ? x.DeletedOn : x.CreatedOn).Distinct().ToList();
        moments.Should().ContainSingle().Which.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        records.Select(x => x.IsDeleted ? x.DeletedByName : x.CreatedByName).Distinct().Should().ContainSingle();
    }

    // the last change is refused, so the ones before it can't be saved either
    [Fact]
    public async Task Send_OneOfTheChangesNotAllowed_NothingSavedAndVersionUnchanged()
    {
        // arrange
        var caller = await AddUser("nothing-caller", [.. _required, Permissions.Users.Read]);
        var (allowed, forbidden) = (await AddRole("nothing-allowed", Permissions.Users.Read), await AddRole("nothing-forbidden", Permissions.Users.Create));
        var userId = (await AddUser("nothing", [Permissions.Labels.Read])).Id;
        var before = await GetAccess(userId);

        // act
        var result = await Change(caller, userId, new ChangeUserAccess { AddRoleIds = [allowed, forbidden], AddPermissions = [Permissions.Users.Read], RemovePermissions = [Permissions.Labels.Read] });

        // assert
        result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().EndWith($"missing: {Permissions.Users.Create}");
        (await GetAccess(userId)).Should().BeEquivalentTo(before);
    }

    [Fact]
    public async Task Send_DeletedRole_ValidationErrorWithTheSameTextAsForUnknownOne()
    {
        // arrange
        var caller = await AddUser("deleted-role-caller", isAdministrator: true);
        var (deleted, unknown) = (await AddRole("deleted-role"), Guid.CreateVersion7());
        await Save(async x => x.Roles.Remove(await x.Roles.WhereNotDeleted().SingleAsync(r => r.Id == deleted, Ct)));

        // act
        var result = await Change(caller, (await AddUser("deleted-role")).Id, new ChangeUserAccess { AddRoleIds = [deleted, unknown] });

        // assert
        result.Error.Should().BeOfType<ValidationError>().Which.Failures.Should().BeEquivalentTo(new Dictionary<string, string[]>
        {
            ["AddRoleIds[0]"] = [$"Role with id '{deleted}' was not found"],
            ["AddRoleIds[1]"] = [$"Role with id '{unknown}' was not found"],
        });
    }

    // before anything else is checked, so the answer is the same whatever the request asks for
    [Theory]
    [InlineData("allowed")]
    [InlineData("unknown role")]
    [InlineData("missing permission")]
    public async Task Send_DeletedUser_NotFoundError(string change)
    {
        // arrange
        var caller = await AddUser($"deleted-user-caller-{change}", [.. _required, Permissions.Users.Read]);
        var changes = change switch
        {
            "allowed" => new ChangeUserAccess { AddPermissions = [Permissions.Users.Read] },
            "unknown role" => new ChangeUserAccess { AddRoleIds = [Guid.CreateVersion7()] },
            _ => new ChangeUserAccess { AddPermissions = [Permissions.Users.Create] },
        };

        // act
        var result = await Change(caller, TestUsers.User03DeletedInactive.Id, changes, Guid.Empty);

        // assert
        result.Error.Should().BeOfType<NotFoundError>();
    }

    [Fact]
    public async Task Send_ListTooLong_ValidationErrorBeforeAnythingElse()
        => (await Change(TestCallers.Nobody, Guid.Empty, new ChangeUserAccess { AddPermissions = [.. Enumerable.Repeat("x", 101)] }, Guid.Empty)).Error.Should().BeOfType<ValidationError>().Which.Failures.Keys.Should().Equal("AddPermissions");

    // everything that the caller saw, and also what was changed back since then
    [Theory]
    [InlineData("role given")]
    [InlineData("role given and taken away again")]
    [InlineData("role taken away and given again")]
    [InlineData("permission given")]
    [InlineData("permission given and taken away again")]
    [InlineData("permission taken away and given again")]
    [InlineData("role renamed")]
    [InlineData("role renamed and back again")]
    [InlineData("role got a permission")]
    [InlineData("role got a permission and lost it again")]
    [InlineData("user renamed")]
    public async Task Send_ChangedSinceTheCallerLoadedIt_VersionMismatchErrorAndNothingSaved(string change)
    {
        // arrange
        var caller = await AddUser($"{change}-caller", isAdministrator: true);
        var (had, other) = (await AddRole($"{change}-had"), await AddRole($"{change}-other"));
        var userId = (await AddUser($"{change}", [Permissions.Countries.Read], roleIds: [had])).Id;
        var version = (await GetAccess(userId)).Version;
        (await GetAccess(userId)).Version.Should().Be(version, "nothing has changed yet");

        // act
        switch (change)
        {
            case "role given": await GiveRole(other); break;
            case "role given and taken away again": await GiveRole(other); await TakeRole(other); break;
            case "role taken away and given again": await TakeRole(had); await GiveRole(had); break;
            case "permission given": await GivePermission(Permissions.Users.Read); break;
            case "permission given and taken away again": await GivePermission(Permissions.Users.Read); await TakePermission(Permissions.Users.Read); break;
            case "permission taken away and given again": await TakePermission(Permissions.Countries.Read); await GivePermission(Permissions.Countries.Read); break;
            case "role renamed": await Rename("new"); break;
            case "role renamed and back again": await Rename("new"); await Rename("had"); break;
            case "role got a permission": await ChangeRolePermission(add: true); break;
            case "role got a permission and lost it again": await ChangeRolePermission(add: true); await ChangeRolePermission(add: false); break;
            case "user renamed": await Save(async x => (await x.Users.WhereNotDeleted().AsTracking().SingleAsync(u => u.Id == userId, Ct)).Username = $"{change}-new"); break;
            default: throw new ArgumentOutOfRangeException(nameof(change), change, null);
        }
        var before = await GetAccess(userId);
        var changes = new ChangeUserAccess { AddPermissions = [Permissions.Labels.Read], RemoveRoleIds = [had] };
        var outdated = await Change(caller, userId, changes, version);

        // assert
        outdated.Error.Should().BeOfType<VersionMismatchError>();
        before.Version.Should().NotBe(version);
        (await GetAccess(userId)).Should().BeEquivalentTo(before);
        (await Change(caller, userId, changes)).IsSuccess.Should().BeTrue(); // with the new version

        async Task GiveRole(Guid roleId) => (await Run(x => x.Send(new AddUserRoleRequest { CurrentUser = caller, RoleId = roleId, UserId = userId }, Ct))).IsSuccess.Should().BeTrue();
        async Task TakeRole(Guid roleId) => (await Run(x => x.Send(new RemoveUserRoleRequest { CurrentUser = caller, RoleId = roleId, UserId = userId }, Ct))).IsSuccess.Should().BeTrue();
        async Task GivePermission(string permission) => (await Run(x => x.Send(new AddUserPermissionRequest { CurrentUser = caller, Permission = permission, UserId = userId }, Ct))).IsSuccess.Should().BeTrue();
        async Task TakePermission(string permission) => (await Run(x => x.Send(new RemoveUserPermissionRequest { CurrentUser = TestCallers.Nobody, Permission = permission, UserId = userId }, Ct))).IsSuccess.Should().BeTrue();
        Task Rename(string name) => Save(async x => (await x.Roles.WhereNotDeleted().AsTracking().SingleAsync(r => r.Id == had, Ct)).Name = $"{change}-{name}");
        Task ChangeRolePermission(bool add) => Save(async x =>
        {
            if (add) x.RolePermissions.Add(new RolePermission { Id = x.CreateSequentialGuid(), Permission = Permissions.People.Read, RoleId = had });
            else x.RolePermissions.Remove(await x.RolePermissions.WhereNotDeleted().SingleAsync(p => p.RoleId == had, Ct));
            (await x.Roles.WhereNotDeleted().AsTracking().SingleAsync(r => r.Id == had, Ct)).Version = Guid.NewGuid();
        });
    }

    [Fact]
    public async Task Send_SameChangeAtTheSameMoment_OneSucceedsAndOthersVersionMismatchError()
    {
        // arrange
        var caller = await AddUser("concurrent-caller", isAdministrator: true);
        var roleId = await AddRole("concurrent");
        var userId = (await AddUser("concurrent")).Id;
        var version = (await GetAccess(userId)).Version;
        var changes = new ChangeUserAccess { AddRoleIds = [roleId], AddPermissions = [Permissions.Users.Read] };

        // act
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Change(caller, userId, changes, version)));

        // assert
        results.Count(x => x.IsSuccess).Should().Be(1);
        results.Where(x => x.IsFailure).Should().AllSatisfy(x => x.Error.Should().BeOfType<VersionMismatchError>());
        (await Load(x => x.UserRoles.IncludingDeletedUnchecked().CountAsync(r => r.UserId == userId, Ct))).Should().Be(1);
        (await Load(x => x.UserPermissions.IncludingDeletedUnchecked().CountAsync(p => p.UserId == userId, Ct))).Should().Be(1);
    }

    // without a lock SQL Server ends some of these requests with an error (a deadlock), and changes that have nothing in common can all be saved
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Send_ManyChangesAtTheSameMoment_OneSucceedsAndOthersVersionMismatchError(bool sameChange)
    {
        // arrange
        var caller = await AddUser($"many-{sameChange}", isAdministrator: true);
        var permissions = Permissions.All.Order(StringComparer.Ordinal).Take(20).ToArray();
        string[][] added = sameChange ? [permissions, [.. permissions.Reverse()], permissions, [.. permissions.Reverse()]] : [.. permissions.Chunk(5)];

        for (var round = 0; round < 10; round++)
        {
            var userId = (await AddUser($"many-{sameChange}-{round}")).Id;
            var version = (await GetAccess(userId)).Version;

            // act
            var results = await Task.WhenAll(added.Select(x => Change(caller, userId, new ChangeUserAccess { AddPermissions = x }, version)));

            // assert
            results.Count(x => x.IsSuccess).Should().Be(1);
            results.Where(x => x.IsFailure).Should().AllSatisfy(x => x.Error.Should().BeOfType<VersionMismatchError>());
            (await GetAccess(userId)).DirectPermissions.Should().BeEquivalentTo(added[Array.FindIndex(results, x => x.IsSuccess)]);
        }
    }

    // the caller is loaded before the body of a request is read, which someone can send slowly to keep what is taken away from them in the meantime
    [Theory]
    [InlineData(Permissions.Users.ManageAccess)]
    [InlineData(Permissions.Users.ReadAccess)]
    public async Task Send_RequiredPermissionTakenAwaySinceTheRequestStarted_PermissionRequiredErrorAndNothingSaved(string permission)
    {
        // arrange
        var caller = await AddUser($"slow-{permission}", _required);
        var userId = (await AddUser($"slow-{permission}-user", [Permissions.Countries.Read])).Id;

        // act
        await Save(async x => x.UserPermissions.Remove(await x.UserPermissions.WhereNotDeleted().SingleAsync(p => p.UserId == caller.Id && p.Permission == permission, Ct)));
        var result = await Change(caller, userId, new ChangeUserAccess { RemovePermissions = [Permissions.Countries.Read] });

        // assert
        result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().Be($"This requires the permission '{permission}'");
        (await GetAccess(userId)).DirectPermissions.Should().Equal(Permissions.Countries.Read);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Send_CallerDisabledOrDeletedSinceTheRequestStarted_UserNotActiveErrorAndNothingSaved(bool delete)
    {
        // arrange
        var caller = await AddUser($"slow-gone-{delete}", isAdministrator: true);
        var userId = (await AddUser($"slow-gone-{delete}-user")).Id;

        // act
        await Save(async x =>
        {
            var user = await x.Users.WhereNotDeleted().AsTracking().SingleAsync(u => u.Id == caller.Id, Ct);
            if (delete) x.Users.Remove(user);
            else user.IsActive = false;
        });
        var result = await Change(caller, userId, new ChangeUserAccess { AddPermissions = [Permissions.Users.Read] });

        // assert
        result.Error.Should().BeOfType<UserNotActiveError>();
        (await GetAccess(userId)).Permissions.Should().BeEmpty();
    }

    // they can still change access because of another role, so only what they can give out has become less
    [Fact]
    public async Task Send_OnlyAdministratorTakenAwaySinceTheRequestStarted_CantGiveOrTakeAdministratorOrGiveItsPermissions()
    {
        // arrange
        var roleId = await AddRole("slow-managers", _required);
        var caller = await AddUser("slow-administrator", roleIds: [roleId], isAdministrator: true);
        var userId = (await AddUser("slow-administrator-user", [Permissions.Countries.Read])).Id;

        // act
        await Save(async x => x.UserRoles.Remove(await x.UserRoles.WhereNotDeleted().SingleAsync(r => r.UserId == caller.Id && r.RoleId == SystemRoles.Administrator.Id, Ct)));
        var administrator = await Change(caller, userId, new ChangeUserAccess { AddRoleIds = [SystemRoles.Administrator.Id] });
        var permission = await Change(caller, userId, new ChangeUserAccess { AddPermissions = [Permissions.Users.Create] });
        var otherId = (await AddUser("slow-administrator-other", isAdministrator: true)).Id;
        var taken = await Change(caller, otherId, new ChangeUserAccess { RemoveRoleIds = [SystemRoles.Administrator.Id] });

        // assert
        taken.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().StartWith("Only administrators");
        administrator.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().StartWith("Only administrators");
        permission.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().EndWith($"missing: {Permissions.Users.Create}");
        (await GetAccess(userId)).Permissions.Should().Equal(Permissions.Countries.Read);
        (await Change(caller, userId, new ChangeUserAccess { RemovePermissions = [Permissions.Countries.Read] })).IsSuccess.Should().BeTrue(); // the other role still allows this
    }

    #region helpers
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // with the current version, unless the test states another one
    private async Task<Result<Success>> Change(CurrentUser caller, Guid userId, ChangeUserAccess changes, Guid? version = null)
    {
        var request = new ChangeUserAccessRequest { CurrentUser = caller, Model = changes, UserId = userId, Version = version ?? (await GetAccess(userId)).Version };
        return await Run(x => x.Send(request, Ct));
    }

    private async Task<UserAccessModel> GetAccess(Guid userId) => (await Run(x => x.Send(new GetUserAccessRequest { UserId = userId }, Ct))).Value;

    // returns the user as they are when a request of them starts
    private async Task<CurrentUser> AddUser(string username, string[]? permissions = null, Guid[]? roleIds = null, bool isAdministrator = false)
    {
        var (id, personId) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        await Save(x =>
        {
            x.People.Add(new Person { Id = personId });
            x.Users.Add(new User { Id = id, IsActive = true, PersonId = personId, Username = username });
            x.UserPermissions.AddRange((permissions ?? []).Select(p => new UserPermission { Id = Guid.CreateVersion7(), Permission = p, UserId = id }));
            x.UserRoles.AddRange((roleIds ?? []).Concat(isAdministrator ? [SystemRoles.Administrator.Id] : []).Select(r => new UserRole { Id = Guid.CreateVersion7(), RoleId = r, UserId = id }));
            return Task.CompletedTask;
        });
        return new CurrentUser(Id: id, Username: username, Permissions: isAdministrator ? Permissions.All : (permissions ?? []).ToHashSet()) { IsAdministrator = isAdministrator };
    }

    private async Task<Guid> AddRole(string name, params string[] permissions)
    {
        var id = Guid.CreateVersion7();
        await Save(x =>
        {
            x.Roles.Add(new Role { Id = id, Name = name });
            x.RolePermissions.AddRange(permissions.Select(p => new RolePermission { Id = Guid.CreateVersion7(), Permission = p, RoleId = id }));
            return Task.CompletedTask;
        });
        return id;
    }

    private async Task Save(Func<IApplicationDbContext, Task> change)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        await change(dbContext);
        await dbContext.SaveChangesAsync(Ct);
    }

    private async Task<T> Load<T>(Func<IApplicationDbContext, Task<T>> load)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await load(scope.ServiceProvider.GetRequiredService<IApplicationDbContext>());
    }

    // each request gets its own scope, as in the Api
    private async Task<T> Run<T>(Func<IMediator, Task<T>> send)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await send(scope.ServiceProvider.GetRequiredService<IMediator>());
    }
    #endregion
}
