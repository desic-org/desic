using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Common.Models;
using Desic.Application.Roles;
using Desic.Application.Roles.AddPermission;
using Desic.Application.Roles.Create;
using Desic.Application.Roles.Delete;
using Desic.Application.Roles.Get;
using Desic.Application.Roles.List;
using Desic.Application.Roles.RemovePermission;
using Desic.Application.Roles.Update;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Roles;

public class RoleRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly CurrentUser _administrator = new(Id: TestUsers.User01Active.Id, Username: TestUsers.User01Active.Username, Permissions: Permissions.All);

    [Theory]
    [InlineData("Admin")]
    [InlineData("aDMIN")]
    public async Task ListRolesRequestSend_SeededDatabase_AdministratorIncluded(string text)
    {
        var result = await Run(x => x.Send(new ListRolesRequest { CurrentUser = TestCallers.Nobody, Filter = new RolesFilter { NameContains = text } }, TestContext.Current.CancellationToken));
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(SystemRoles.Administrator.Id);
    }

    // also verifies that the database accepts each property together with the id that is added at the end, including the id itself
    [Theory]
    [InlineData(RolesOrderingProperty.CreatedOn)]
    [InlineData(RolesOrderingProperty.DeletedOn)]
    [InlineData(RolesOrderingProperty.Id)]
    [InlineData(RolesOrderingProperty.ModifiedOn)]
    [InlineData(RolesOrderingProperty.Name)]
    [InlineData(RolesOrderingProperty.NameMatch)] // all names start with the text, so ordered by id
    public async Task ListRolesRequestSend_OnePerPage_EveryRoleReturnedOnceInOrder(RolesOrderingProperty property)
    {
        // arrange: roles with the same dates, added in (about) the order of their ids, because a database can return equal ones in the order in which they were added, which is then not the expected one
        var prefix = $"paging-{property}-";
        var on = new DateTime(2026, 12, 9, 15, 5, 0, DateTimeKind.Utc);
        await using (var scope = ServiceProvider.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            foreach (var (index, id) in Enumerable.Range(1, 4).Select(_ => dbContext.CreateSequentialGuid()).Index())
            {
                dbContext.Roles.Add(new Role { Id = id, Name = $"{prefix}{index + 1}", CreatedById = TestUsers.User01Active.Id, CreatedByTypeId = User.ClassEntityType.Id, CreatedOn = on, ModifiedById = TestUsers.User01Active.Id, ModifiedByTypeId = User.ClassEntityType.Id, ModifiedOn = on });
                await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
            }
        }

        // act
        var names = new List<string>();
        for (var i = 0; i < 4; ++i)
        {
            names.AddRange(await List(property, ascending: false, new Pagination { Count = 1, StartIndex = i }));
        }

        // assert
        var byId = await List(RolesOrderingProperty.Id, ascending: true, new Pagination()); // each database has its own order of ids
        names.Should().Equal(property switch
        {
            RolesOrderingProperty.Name => Enumerable.Range(1, 4).Select(x => $"{prefix}{x}").Reverse(),
            _ => Enumerable.Reverse(byId), // the dates are the same, so ordered by id in the same direction
        });

        async Task<List<string>> List(RolesOrderingProperty orderBy, bool ascending, Pagination pagination)
        {
            var request = new ListRolesRequest { CurrentUser = TestCallers.Nobody, Filter = new RolesFilter { NameContains = prefix }, OrderingMethod = new() { OrderBy = [new() { Ascending = ascending, Property = orderBy }] }, Pagination = pagination };
            return [.. (await Run(x => x.Send(request, TestContext.Current.CancellationToken))).Value.Items.Select(x => x.Name)];
        }
    }

    // expected: one name of each group, or the first ones within a group by name; other databases order names with accents in another way
    // the order by name alone is another one in every case, so that a group that is wrong is noticed
    [Theory]
    [InlineData("nmsupport", new[] { "Nmsupport", "Nmsupport managers", "Accounting nmsupport", "Billing nmsupport", "Customer nmsupport" }, new[] { "Desk nmsupport", "Europe nmsupport", "Help/nmsupport" })]
    [InlineData("NMTEAM", new[] { "nmteam", "Nmteam leaders", "A nmteam", "An/nmteam" }, new string[0])]
    [InlineData("nm%a", new[] { "nm%a", "nm%a more", "nmya nm%a", "nmxa/nm%a" }, new string[0])] // the last two would be in the second group if % meant anything, and the same for _ and [cd]
    [InlineData("nm_b", new[] { "nm_b", "nm_b more", "nmyb nm_b", "nmxb/nm_b" }, new string[0])]
    [InlineData("nm[cd]", new[] { "nm[cd]", "nm[cd] more", "nmd nm[cd]", "nmc/nm[cd]" }, new string[0])]
    [InlineData("nméquipe", new[] { "NMÉquipe", "NMÉquipe b", "Cette nméquipe", "Avant/nméquipe" }, new string[0])]
    [InlineData("NMÉCOLE", new[] { "nmécole", "Nmécole b", "Cette nmÉcole", "Avant/nmécole" }, new string[0])]
    [InlineData("nmİzmir", new[] { "nmİzmir", "nmİzmir b", "Team in nmİzmir", "A team/nmİzmir" }, new string[0])] // the lowercase of this letter isn't the same everywhere
    public async Task ListRolesRequestSend_OrderedByNameMatch_BestMatchesFirst(string text, string[] expected, string[] others)
    {
        // arrange: in another order than the expected one, because a database can return equal ones in the order in which they were added
        foreach (var name in others.Concat(expected).Reverse()) (await SendCreate(name)).IsSuccess.Should().BeTrue();
        var request = new ListRolesRequest
        {
            CurrentUser = TestCallers.Nobody,
            Filter = new RolesFilter { NameContains = text },
            OrderingMethod = new() { OrderBy = [new() { Property = RolesOrderingProperty.NameMatch }, new() { Property = RolesOrderingProperty.Name }] },
            Pagination = new Pagination { Count = 5, IncludeTotalCount = true },
        };

        // act
        var result = await Run(x => x.Send(request, TestContext.Current.CancellationToken));

        // assert
        result.Value.Items.Select(x => x.Name).Should().Equal(expected);
        result.Value.TotalCount.Should().Be(expected.Length + others.Length);
    }

    // both are the order by name then, and SQL Server refuses the same order twice
    [Fact]
    public async Task ListRolesRequestSend_OrderedByNameMatchAndNameWithoutText_OrderedByName()
    {
        foreach (var name in new[] { "nmwithout b", "nmwithout a" }) (await SendCreate(name)).IsSuccess.Should().BeTrue();
        (await List(RolesOrderingProperty.NameMatch, RolesOrderingProperty.Name)).Should().ContainInOrder("nmwithout a", "nmwithout b").And.Equal(await List(RolesOrderingProperty.Name));

        async Task<List<string>> List(params RolesOrderingProperty[] properties)
        {
            var request = new ListRolesRequest { CurrentUser = TestCallers.Nobody, OrderingMethod = new() { OrderBy = [.. properties.Select(x => new OrderBy<RolesOrderingProperty> { Property = x })] }, Pagination = new Pagination { Count = 100 } };
            return [.. (await Run(x => x.Send(request, TestContext.Current.CancellationToken))).Value.Items.Select(x => x.Name)];
        }
    }

    [Fact]
    public async Task ListRolesRequestSend_NameContainsTooLong_ValidationError()
        => (await Run(x => x.Send(new ListRolesRequest { CurrentUser = TestCallers.Nobody, Filter = new RolesFilter { NameContains = new string('a', Role.MaxLengthName + 1) } }, TestContext.Current.CancellationToken))).Error.Should().BeOfType<ValidationError>();

    [Fact]
    public async Task ListRolesRequestSend_NameWithOtherCapitals_RoleFound()
    {
        var result = await Run(x => x.Send(new ListRolesRequest { CurrentUser = TestCallers.Nobody, Filter = new RolesFilter { Name = SystemRoles.Administrator.Name.ToUpperInvariant() } }, TestContext.Current.CancellationToken));
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(SystemRoles.Administrator.Id);
    }

    [Fact]
    public async Task GetRoleByIdRequestSend_AdministratorAndOther_OnlyAdministratorIsSystem()
    {
        (await Get(SystemRoles.Administrator.Id)).IsSystem.Should().BeTrue();
        (await Get(await Create("not-system"))).IsSystem.Should().BeFalse();
    }

    [Theory]
    [InlineData("invisible\u200B")]
    [InlineData("\u202Eelbisivni")]
    public async Task CreateAndUpdateRoleRequestSend_NameWithInvisibleCharacter_ValidationError(string name)
    {
        (await SendCreate(name)).Error.Should().BeOfType<ValidationError>();
        (await Update(Guid.Empty, name, Guid.Empty)).Error.Should().BeOfType<ValidationError>();
    }

    [Fact]
    public async Task UpdateRoleRequestSend_PermissionAddedInBetween_VersionMismatchErrorUntilLoadedAgain()
    {
        // arrange
        var created = (await SendCreate("update-valid")).Value;
        (await Add(created.Id)).IsSuccess.Should().BeTrue(); // changes the version of the role
        var version = (await Get(created.Id)).Version;

        // act
        var outdated = await Update(created.Id, "update-valid-new", created.Version);
        var result = await Update(created.Id, "update-valid-new", version);

        // assert
        outdated.Error.Should().BeOfType<VersionMismatchError>();
        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be("update-valid-new");
        result.Value.Permissions.Should().Equal(Permissions.Users.Read);
        result.Value.Version.Should().NotBe(created.Version).And.NotBe(version);
        var stored = await Get(created.Id);
        stored.Should().BeEquivalentTo(result.Value);
        stored.Modified.On.Should().BeAfter(stored.Created.On);
        (await Update(created.Id, "update-valid-again", stored.Version)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateRoleRequestSend_OutdatedVersion_VersionMismatchErrorAndFirstChangeKept()
    {
        // arrange
        var created = (await SendCreate("update-outdated")).Value;
        (await Update(created.Id, "update-outdated-first", created.Version)).IsSuccess.Should().BeTrue();

        // act
        var result = await Update(created.Id, "update-outdated-second", created.Version);

        // assert
        result.Error.Should().BeOfType<VersionMismatchError>();
        (await Get(created.Id)).Name.Should().Be("update-outdated-first");
    }

    [Fact]
    public async Task UpdateRoleRequestSend_OtherCapitals_OnlyConflictWithOtherRole()
    {
        var created = (await SendCreate("update-capitals")).Value;
        (await Update(created.Id, "aDMINISTRATOR", created.Version)).Error.Should().BeOfType<ConflictError>();
        (await Update(created.Id, "Update-Capitals", created.Version)).IsSuccess.Should().BeTrue();
        (await Get(created.Id)).Name.Should().Be("Update-Capitals");
    }

    [Fact]
    public async Task UpdateRoleRequestSend_DeletedRole_NotFoundErrorAndNameAvailable()
    {
        // arrange
        var deleted = (await SendCreate("update-deleted")).Value;
        (await Delete(deleted.Id)).IsSuccess.Should().BeTrue();
        var other = (await SendCreate("update-deleted-other")).Value;

        // act and assert
        (await Update(deleted.Id, "update-deleted-new", deleted.Version)).Error.Should().BeOfType<NotFoundError>();
        (await Update(other.Id, "update-deleted", other.Version)).IsSuccess.Should().BeTrue();
    }

    // what the handlers rely on when a concurrent request renames the role between their own query and save
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChanges_RenamedSinceLoaded_DbUpdateConcurrencyException(bool remove)
    {
        // arrange
        var created = (await SendCreate($"update-loaded-{remove}")).Value;
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var role = await (remove ? dbContext.Roles.WhereNotDeleted() : dbContext.Roles.WhereNotDeleted().AsTracking()).SingleAsync(x => x.Id == created.Id, TestContext.Current.CancellationToken); // tracked or not, as in the handlers
        (await Update(created.Id, $"update-loaded-{remove}-first", created.Version)).IsSuccess.Should().BeTrue();
        if (remove) dbContext.Roles.Remove(role);
        else role.Name = $"update-loaded-{remove}-second";

        // act
        var act = () => dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
        (await Get(created.Id)).Name.Should().Be($"update-loaded-{remove}-first");
    }

    [Fact]
    public async Task AddAndRemoveRolePermissionRequestSend_Repeated_CurrentPermissionsReturnedAndHistoryKept()
    {
        // arrange
        var id = await Create("permission-history");

        // act and assert
        (await Add(id)).IsSuccess.Should().BeTrue();
        (await Add(id)).IsSuccess.Should().BeTrue(); // no change
        (await GetPermissions(id)).Should().Equal(Permissions.Users.Read);
        (await Remove(id)).IsSuccess.Should().BeTrue();
        (await Remove(id)).IsSuccess.Should().BeTrue(); // no change
        (await GetPermissions(id)).Should().BeEmpty();
        (await Add(id)).IsSuccess.Should().BeTrue();
        (await GetPermissions(id)).Should().Equal(Permissions.Users.Read);

        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var records = await dbContext.RolePermissions.IncludingDeletedUnchecked().Where(x => x.RoleId == id).ToListAsync(TestContext.Current.CancellationToken);
        records.Select(x => x.IsDeleted).Should().BeEquivalentTo([true, false]);
    }

    [Fact]
    public async Task AddRolePermissionRequestSend_Concurrent_AllSucceedAndAddedOnce()
    {
        // arrange
        var id = await Create("permission-concurrent");

        // act
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Add(id)));

        // assert
        results.Should().AllSatisfy(x => x.IsSuccess.Should().BeTrue());
        (await GetPermissions(id)).Should().Equal(Permissions.Users.Read);
    }

    // each of these changes the version of the role, so without trying again only one of them would succeed
    [Fact]
    public async Task AddAndRemoveRolePermissionRequestSend_DifferentOnesAtSameMoment_AllSucceed()
    {
        // arrange
        var id = await Create("permissions-concurrent");
        string[] permissions = [Permissions.Countries.Read, Permissions.People.Read, Permissions.Roles.Read, Permissions.Users.Read, Permissions.Users.Update];

        // act and assert
        var added = await Task.WhenAll(permissions.Select(x => Add(id, x)));
        added.Should().AllSatisfy(x => x.IsSuccess.Should().BeTrue());
        (await GetPermissions(id)).Should().Equal(permissions);

        var removed = await Task.WhenAll(permissions.Skip(1).Select(x => Remove(id, x)));
        removed.Should().AllSatisfy(x => x.IsSuccess.Should().BeTrue());
        (await GetPermissions(id)).Should().Equal(permissions[0]);

        await using var scope = ServiceProvider.CreateAsyncScope();
        var records = await scope.ServiceProvider.GetRequiredService<IApplicationDbContext>().RolePermissions.IncludingDeletedUnchecked().CountAsync(x => x.RoleId == id, TestContext.Current.CancellationToken);
        records.Should().Be(permissions.Length); // no attempt that failed left anything behind
    }

    [Fact]
    public async Task AddAndRemoveRolePermissionRequestSend_OnlyWhenSomethingChanges_RoleModifiedWithNewVersion()
    {
        // arrange
        var id = await Create("permission-modified");
        var roles = new List<RoleModel> { await Get(id) };

        // act
        foreach (var change in new Func<Guid, string, Task<Result<Success>>>[] { Add, Add, Remove, Remove })
        {
            (await change(id, Permissions.Users.Read)).IsSuccess.Should().BeTrue();
            roles.Add(await Get(id));
        }

        // assert
        roles[1].Modified.On.Should().BeAfter(roles[0].Modified.On);
        roles[3].Modified.On.Should().BeAfter(roles[2].Modified.On);
        roles[1].Version.Should().NotBe(roles[0].Version);
        roles[3].Version.Should().NotBe(roles[2].Version);
        roles[2].Should().BeEquivalentTo(roles[1]); // the second time nothing changes
        roles[4].Should().BeEquivalentTo(roles[3]);
        roles[4].Created.Should().BeEquivalentTo(roles[0].Created);
    }

    [Fact]
    public async Task DeleteRoleRequestSend_RoleWithPermission_NotFoundAfterwardsAndNameAvailable()
    {
        // arrange
        const string name = "deleted-name";
        var id = await Create(name);
        await Add(id);

        // act
        var result = await Delete(id);

        // assert
        result.IsSuccess.Should().BeTrue();
        (await Run(x => x.Send(new GetRoleByIdRequest { CurrentUser = TestCallers.Nobody, Id = id }, TestContext.Current.CancellationToken))).Error.Should().BeOfType<NotFoundError>();
        (await Delete(id)).Error.Should().BeOfType<NotFoundError>();
        (await GetPermissions(await Create(name))).Should().BeEmpty(); // a new role, without the permissions of the deleted one
    }

    [Fact]
    public async Task DeleteRoleRequestSend_OnlyDeletedUsersOrRemovedFromUsers_Success()
    {
        // arrange
        var id = await Create("deleted-unused");
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var removed = new UserRole { Id = dbContext.CreateSequentialGuid(), RoleId = id, UserId = TestUsers.User01Active.Id };
        dbContext.UserRoles.AddRange(removed, new UserRole { Id = dbContext.CreateSequentialGuid(), RoleId = id, UserId = TestUsers.User03DeletedInactive.Id });
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        (await Delete(id)).Error.Should().BeOfType<ConflictError>();

        // act
        dbContext.UserRoles.Remove(removed);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        (await Delete(id)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task CreateRoleRequestSend_Concurrent_OneCreatedAndOthersConflict()
    {
        // act
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SendCreate("created-concurrent")));

        // assert
        results.Count(x => x.IsSuccess).Should().Be(1);
        results.Where(x => x.IsFailure).Should().AllSatisfy(x => x.Error.Should().BeOfType<ConflictError>());
    }

    [Fact]
    public async Task CreateRoleRequestSend_ExistingNameWithOtherCapitals_ConflictError()
    {
        await Create("created-capitals");
        (await SendCreate("Created-Capitals")).Error.Should().BeOfType<ConflictError>();
    }

    private Task<Result<Success>> Add(Guid id) => Add(id, Permissions.Users.Read);
    private Task<Result<Success>> Add(Guid id, string permission) => Run(x => x.Send(new AddRolePermissionRequest { CurrentUser = _administrator, Permission = permission, RoleId = id }, TestContext.Current.CancellationToken));
    private async Task<Guid> Create(string name) => (await SendCreate(name)).Value.Id;
    private Task<Result<Success>> Delete(Guid id) => Run(x => x.Send(new DeleteRoleRequest { CurrentUser = TestCallers.Nobody, Id = id }, TestContext.Current.CancellationToken));
    private async Task<RoleModel> Get(Guid id) => (await Run(x => x.Send(new GetRoleByIdRequest { CurrentUser = TestCallers.Nobody, Id = id }, TestContext.Current.CancellationToken))).Value;
    private async Task<IReadOnlyList<string>> GetPermissions(Guid id) => (await Get(id)).Permissions;
    private Task<Result<Success>> Remove(Guid id) => Remove(id, Permissions.Users.Read);
    private Task<Result<Success>> Remove(Guid id, string permission) => Run(x => x.Send(new RemoveRolePermissionRequest { CurrentUser = TestCallers.Nobody, Permission = permission, RoleId = id }, TestContext.Current.CancellationToken));
    private Task<Result<CreateRoleResult>> SendCreate(string name) => Run(x => x.Send(new CreateRoleRequest { CurrentUser = _administrator, Model = new CreateRole { Name = name } }, TestContext.Current.CancellationToken));

    private Task<Result<RoleModel>> Update(Guid id, string name, Guid version) => Run(x => x.Send(new UpdateRoleRequest { CurrentUser = _administrator, Id = id, Model = new UpdateRole { Name = name }, Version = version }, TestContext.Current.CancellationToken));

    // each request gets its own scope, as in the Api
    private async Task<T> Run<T>(Func<IMediator, Task<T>> send)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await send(scope.ServiceProvider.GetRequiredService<IMediator>());
    }
}
