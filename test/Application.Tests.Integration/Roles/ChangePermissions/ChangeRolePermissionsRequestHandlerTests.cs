using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Roles;
using Desic.Application.Roles.AddPermission;
using Desic.Application.Roles.ChangePermissions;
using Desic.Application.Roles.Create;
using Desic.Application.Roles.Delete;
using Desic.Application.Roles.Get;
using Desic.Application.Roles.RemovePermission;
using Desic.Application.Roles.Update;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.People;
using Desic.Domain.Roles;
using Desic.Domain.UserPermissions;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Roles.ChangePermissions;

// each test uses its own users and roles, because they share a database
public class ChangeRolePermissionsRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly string[] _required = [Permissions.Roles.Manage, Permissions.Roles.Read];

    [Fact]
    public async Task Send_AddedAndRemoved_SavedAtTheSameMomentAsTheRoleAndHistoryKept()
    {
        // arrange
        var caller = await AddUser("role-history", isAdministrator: true);
        var roleId = await Create(caller, "history", Permissions.Countries.Read, Permissions.Labels.Read);
        var before = await Get(roleId);

        // act
        var result = await Change(caller, roleId, new ChangeRolePermissions { AddPermissions = [Permissions.Users.Read], RemovePermissions = [Permissions.Countries.Read] });

        // assert
        result.IsSuccess.Should().BeTrue();
        var after = await Get(roleId);
        after.Permissions.Should().Equal(Permissions.Labels.Read, Permissions.Users.Read);
        after.Version.Should().NotBe(before.Version);
        after.Modified.On.Should().BeAfter(before.Modified.On);
        var records = await Load(x => x.RolePermissions.IncludingDeletedUnchecked().Where(p => p.RoleId == roleId).ToListAsync(Ct));
        records.Select(x => (x.Permission, x.IsDeleted)).Should().BeEquivalentTo([(Permissions.Countries.Read, true), (Permissions.Labels.Read, false), (Permissions.Users.Read, false)]);
        records.Single(x => x.Permission == Permissions.Countries.Read).DeletedOn.Should().Be(after.Modified.On);
        records.Single(x => x.Permission == Permissions.Users.Read).CreatedOn.Should().Be(after.Modified.On);
        records.Single(x => x.Permission == Permissions.Labels.Read).CreatedOn.Should().Be(before.Created.On);
    }

    [Fact]
    public async Task Send_OneOfTheChangesNotAllowed_NothingSavedAndVersionUnchanged()
    {
        // arrange
        var caller = await AddUser("role-nothing", [.. _required, Permissions.Users.Read, Permissions.Labels.Read]);
        var roleId = await Create(caller, "nothing", Permissions.Labels.Read);
        var before = await Get(roleId);

        // act
        var result = await Change(caller, roleId, new ChangeRolePermissions { AddPermissions = [Permissions.Users.Read, Permissions.Users.Create], RemovePermissions = [Permissions.Labels.Read] });

        // assert
        result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().EndWith($"missing: {Permissions.Users.Create}");
        (await Get(roleId)).Should().BeEquivalentTo(before);
    }

    // what was collected for a role is refused when it was changed since then, also when it was renamed, because names can be exchanged on purpose
    [Theory]
    [InlineData("renamed")]
    [InlineData("permission added")]
    [InlineData("permission added and removed again")]
    [InlineData("permissions changed together")]
    public async Task Send_ChangedSinceTheCallerLoadedIt_VersionMismatchErrorAndNothingSaved(string change)
    {
        // arrange
        var caller = await AddUser($"role {change}", isAdministrator: true);
        var roleId = await Create(caller, change, Permissions.Labels.Read);
        var version = (await Get(roleId)).Version;

        // act
        if (change == "renamed") (await Run(x => x.Send(new UpdateRoleRequest { CurrentUser = caller, Id = roleId, Model = new UpdateRole { Name = "renamed-new" }, Version = version }, Ct))).IsSuccess.Should().BeTrue();
        else if (change == "permissions changed together") (await Change(caller, roleId, new ChangeRolePermissions { AddPermissions = [Permissions.People.Read] })).IsSuccess.Should().BeTrue();
        else (await Run(x => x.Send(new AddRolePermissionRequest { CurrentUser = caller, Permission = Permissions.People.Read, RoleId = roleId }, Ct))).IsSuccess.Should().BeTrue();
        if (change == "permission added and removed again") (await Run(x => x.Send(new RemoveRolePermissionRequest { CurrentUser = TestCallers.Nobody, Permission = Permissions.People.Read, RoleId = roleId }, Ct))).IsSuccess.Should().BeTrue();
        var before = await Get(roleId);
        var changes = new ChangeRolePermissions { AddPermissions = [Permissions.Users.Read], RemovePermissions = [Permissions.Labels.Read] };
        var outdated = await Change(caller, roleId, changes, version);

        // assert
        outdated.Error.Should().BeOfType<VersionMismatchError>();
        (await Get(roleId)).Should().BeEquivalentTo(before);
        (await Change(caller, roleId, changes)).IsSuccess.Should().BeTrue(); // with the new version
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Send_ChangesAtTheSameMoment_OneSucceedsAndOthersVersionMismatchError(bool sameChange)
    {
        // arrange
        var caller = await AddUser($"role-concurrent-{sameChange}", isAdministrator: true);
        var roleId = await Create(caller, $"concurrent-{sameChange}");
        var version = (await Get(roleId)).Version;

        // act
        var results = await Task.WhenAll(Permissions.All.Order().Take(5).Select(x => Change(caller, roleId, new ChangeRolePermissions { AddPermissions = [sameChange ? Permissions.Users.Read : x] }, version)));

        // assert
        results.Count(x => x.IsSuccess).Should().Be(1);
        results.Where(x => x.IsFailure).Should().AllSatisfy(x => x.Error.Should().BeOfType<VersionMismatchError>());
        (await Get(roleId)).Permissions.Should().ContainSingle();
        (await Load(x => x.RolePermissions.IncludingDeletedUnchecked().CountAsync(p => p.RoleId == roleId, Ct))).Should().Be(1);
    }

    // without a lock SQL Server ends some of these requests with an error (a deadlock)
    [Fact]
    public async Task Send_ManyChangesAtTheSameMoment_OneSucceedsAndOthersVersionMismatchError()
    {
        // arrange
        var caller = await AddUser("role-many", isAdministrator: true);
        var permissions = Permissions.All.Order(StringComparer.Ordinal).Take(20).ToArray();

        for (var round = 0; round < 25; round++)
        {
            var roleId = await Create(caller, $"many-{round}");
            var version = (await Get(roleId)).Version;

            // act
            var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Change(caller, roleId, new ChangeRolePermissions { AddPermissions = permissions }, version)));

            // assert
            results.Count(x => x.IsSuccess).Should().Be(1);
            results.Where(x => x.IsFailure).Should().AllSatisfy(x => x.Error.Should().BeOfType<VersionMismatchError>());
            (await Get(roleId)).Permissions.Should().BeEquivalentTo(permissions);
        }
    }

    [Fact]
    public async Task Send_DeletedRole_NotFoundError()
    {
        var caller = await AddUser("role-deleted", isAdministrator: true);
        var roleId = await Create(caller, "deleted");
        var version = (await Get(roleId)).Version;
        (await Run(x => x.Send(new DeleteRoleRequest { CurrentUser = TestCallers.Nobody, Id = roleId }, Ct))).IsSuccess.Should().BeTrue();
        (await Change(caller, roleId, new ChangeRolePermissions { AddPermissions = [Permissions.Users.Read] }, version)).Error.Should().BeOfType<NotFoundError>();
    }

    [Fact]
    public async Task Send_InvalidLists_ValidationErrorBeforeAnythingElse()
    {
        (await Change(TestCallers.Nobody, Guid.Empty, new ChangeRolePermissions { AddPermissions = ["unknown"] }, Guid.Empty)).Error.Should().BeOfType<ValidationError>().Which.Failures.Keys.Should().Equal("AddPermissions[0]");
        (await SendCreate(TestCallers.Nobody, "invalid", "unknown")).Error.Should().BeOfType<ValidationError>().Which.Failures.Keys.Should().Equal("Permissions[0]");
    }

    [Fact]
    public async Task CreateSend_WithPermissions_SavedWithTheRole()
    {
        var caller = await AddUser("role-create", [Permissions.Roles.Manage, Permissions.Users.Read, Permissions.People.Read]);
        var roleId = await Create(caller, "create", Permissions.Users.Read, Permissions.People.Read);
        var role = await Get(roleId);
        role.Permissions.Should().Equal(Permissions.People.Read, Permissions.Users.Read);
        role.Modified.On.Should().Be(role.Created.On);
    }

    // the caller is loaded before the body of a request is read, which someone can send slowly to keep what is taken away from them in the meantime
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Send_CallerDisabledOrLostManageSinceTheRequestStarted_ErrorAndNothingSaved(bool disable)
    {
        // arrange
        var caller = await AddUser($"role-slow-{disable}", [.. _required, Permissions.Users.Read]);
        var roleId = await Create(caller, $"slow-{disable}");

        // act
        await Save(async x =>
        {
            if (disable) (await x.Users.WhereNotDeleted().AsTracking().SingleAsync(u => u.Id == caller.Id, Ct)).IsActive = false;
            else x.UserPermissions.Remove(await x.UserPermissions.WhereNotDeleted().SingleAsync(p => p.UserId == caller.Id && p.Permission == Permissions.Roles.Manage, Ct));
        });
        Error[] errors =
        [
            (await Change(caller, roleId, new ChangeRolePermissions { AddPermissions = [Permissions.Users.Read] })).Error,
            (await SendCreate(caller, $"slow-new-{disable}", Permissions.Users.Read)).Error,
        ];

        // assert
        if (disable) errors.Should().AllBeOfType<UserNotActiveError>();
        else errors.Should().AllBeOfType<PermissionRequiredError>().Which.Should().AllSatisfy(x => x.Message.Should().Be($"This requires the permission '{Permissions.Roles.Manage}'"));
        (await Get(roleId)).Permissions.Should().BeEmpty();
        (await Load(x => x.Roles.WhereNotDeleted().AnyAsync(r => r.Name == $"slow-new-{disable}", Ct))).Should().BeFalse();
    }

    // they can still change roles because of another role, so only what they can give out has become less
    [Fact]
    public async Task Send_OnlyAdministratorTakenAwaySinceTheRequestStarted_CantGiveItsPermissions()
    {
        // arrange
        var administrator = await AddUser("role-slow-setup", isAdministrator: true);
        var managers = await Create(administrator, "slow-role-managers", _required);
        var roleId = await Create(administrator, "slow-role", Permissions.Labels.Read);
        var caller = await AddUser("role-slow-administrator", roleIds: [managers], isAdministrator: true);

        // act
        await Save(async x => x.UserRoles.Remove(await x.UserRoles.WhereNotDeleted().SingleAsync(r => r.UserId == caller.Id && r.RoleId == SystemRoles.Administrator.Id, Ct)));
        var changed = await Change(caller, roleId, new ChangeRolePermissions { AddPermissions = [Permissions.Users.Create] });
        var created = await SendCreate(caller, "slow-role-new", Permissions.Users.Create);

        // assert
        changed.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().EndWith($"missing: {Permissions.Users.Create}");
        created.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().EndWith($"missing: {Permissions.Users.Create}");
        (await Get(roleId)).Permissions.Should().Equal(Permissions.Labels.Read);
        (await Load(x => x.Roles.WhereNotDeleted().AnyAsync(r => r.Name == "slow-role-new", Ct))).Should().BeFalse();
        (await Change(caller, roleId, new ChangeRolePermissions { RemovePermissions = [Permissions.Labels.Read] })).IsSuccess.Should().BeTrue(); // the other role still allows this
    }

    #region helpers
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // with the current version, unless the test states another one
    private async Task<Result<Success>> Change(CurrentUser caller, Guid roleId, ChangeRolePermissions changes, Guid? version = null)
    {
        var request = new ChangeRolePermissionsRequest { CurrentUser = caller, Model = changes, RoleId = roleId, Version = version ?? (await Get(roleId)).Version };
        return await Run(x => x.Send(request, Ct));
    }

    private async Task<Guid> Create(CurrentUser caller, string name, params string[] permissions) => (await SendCreate(caller, name, permissions)).Value.Id;

    private Task<Result<CreateRoleResult>> SendCreate(CurrentUser caller, string name, params string[] permissions)
        => Run(x => x.Send(new CreateRoleRequest { CurrentUser = caller, Model = new CreateRole { Name = name, Permissions = permissions } }, Ct));

    private async Task<RoleModel> Get(Guid id) => (await Run(x => x.Send(new GetRoleByIdRequest { CurrentUser = TestCallers.Nobody, Id = id }, Ct))).Value;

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
