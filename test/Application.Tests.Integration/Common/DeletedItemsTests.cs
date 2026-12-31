using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Common.Models;
using Desic.Application.People;
using Desic.Application.People.Get;
using Desic.Application.People.List;
using Desic.Application.Roles;
using Desic.Application.Roles.Delete;
using Desic.Application.Roles.Get;
using Desic.Application.Roles.List;
using Desic.Application.Users;
using Desic.Application.Users.Current;
using Desic.Application.Users.Delete;
using Desic.Application.Users.Get;
using Desic.Application.Users.List;
using Desic.Domain.Authorization;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Common;

// each test uses its own names, because they share a database
public class DeletedItemsTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly CurrentUser _administrator = new(Id: Guid.CreateVersion7(), Username: "administrator", Permissions: Permissions.All) { IsAdministrator = true };
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(DeletedItems.Exclude, "list-present")]
    [InlineData(DeletedItems.Include, "list-deleted", "list-present")]
    [InlineData(DeletedItems.Only, "list-deleted")]
    public async Task ListUsersRequestSend_Deleted_ExpectedUsersWithNamesAndTotalCount(DeletedItems deleted, params string[] expected)
    {
        // arrange
        await AddUserOnce("list-present");
        await AddUserOnce("list-deleted", delete: true);

        // act
        var result = (await Send(new ListUsersRequest { CurrentUser = CallerWith(Permissions.Users.ReadDeleted), Filter = new UsersFilter { Deleted = deleted, UsernameContains = "list-" }, Pagination = new Pagination { IncludeTotalCount = true } })).Value;

        // assert
        result.Items.Select(x => x.Username).Should().Equal(expected);
        result.TotalCount.Should().Be(expected.Length);
        result.Items.Should().AllSatisfy(x => x.DisplayName.Should().Be($"Name of {x.Username}")); // also of the deleted person, without people.read-deleted
        result.Items.Should().AllSatisfy(x => (x.Deleted != null).Should().Be(x.Username == "list-deleted"));
    }

    [Theory]
    [InlineData(DeletedItems.Exclude, null, "people-present")]
    [InlineData(DeletedItems.Include, null, "people-deleted", "people-present")]
    [InlineData(DeletedItems.Only, null, "people-deleted")]
    [InlineData(DeletedItems.Only, true, "people-deleted")] // has the user that was deleted together with the person
    [InlineData(DeletedItems.Only, false)]
    public async Task ListPeopleRequestSend_Deleted_ExpectedPeopleWithUserIds(DeletedItems deleted, bool? hasUser, params string[] expected)
    {
        // arrange
        var ids = new Dictionary<string, Guid> { ["people-present"] = await AddUserOnce("people-present"), ["people-deleted"] = await AddUserOnce("people-deleted", delete: true) };

        // act
        var items = (await Send(new ListPeopleRequest { CurrentUser = CallerWith(Permissions.People.ReadDeleted), Filter = new PeopleFilter { Deleted = deleted, HasUser = hasUser, NameContains = "name of people-" } })).Value.Items;

        // assert
        items.Select(x => x.DisplayName).Should().Equal(expected.Select(x => $"Name of {x}"));
        items.Select(x => x.UserId).Should().Equal(expected.Select(x => (Guid?)ids[x])); // also without users.read-deleted
    }

    // the name of a role finds who has the role with that name now; its deleted users still have the roles that they had when they were deleted
    [Theory]
    [InlineData(DeletedItems.Exclude, "ROLE-support", "role-present")]
    [InlineData(DeletedItems.Include, "ROLE-support", "role-deleted", "role-present")]
    [InlineData(DeletedItems.Only, "ROLE-support", "role-deleted")]
    [InlineData(DeletedItems.Include, "role-unknown")]
    public async Task ListUsersRequestSend_RoleWithOtherCapitals_OnlyUsersWhoHaveIt(DeletedItems deleted, string role, params string[] expected)
    {
        // arrange
        if (!await Load(x => x.Roles.WhereNotDeleted().AnyAsync(r => r.Name == "role-support", Ct))) // the cases use the same users
        {
            // a deleted role with the same name, which only a deleted user still has
            var previousRoleId = await AddRole("role-support");
            await GiveRole(await AddUserOnce("role-previous"), previousRoleId);
            await Send(new DeleteUserRequest { CurrentUser = _administrator, Id = await AddUserOnce("role-previous") });
            (await Send(new DeleteRoleRequest { CurrentUser = TestCallers.Nobody, Id = previousRoleId })).IsSuccess.Should().BeTrue();

            var roleId = await AddRole("role-support");
            foreach (var username in new[] { "role-present", "role-deleted", "role-taken-away" }) await GiveRole(await AddUserOnce(username), roleId);
            await Send(new DeleteUserRequest { CurrentUser = _administrator, Id = await AddUserOnce("role-deleted") });
            var takenAwayId = await AddUserOnce("role-taken-away");
            await Change(async x => x.UserRoles.Remove(await x.UserRoles.WhereNotDeleted().SingleAsync(r => r.UserId == takenAwayId, Ct)));
            await GiveRole(await AddUserOnce("role-other"), await AddRole("role-other"));
        }

        // act
        var result = (await Send(new ListUsersRequest { CurrentUser = CallerWith(Permissions.Users.ReadAccess, Permissions.Users.ReadDeleted), Filter = new UsersFilter { Deleted = deleted, Role = role }, Pagination = new Pagination { IncludeTotalCount = true } })).Value;

        // assert
        result.Items.Select(x => x.Username).Should().Equal(expected);
        result.TotalCount.Should().Be(expected.Length);
    }

    // the id of a role keeps finding its users after it is renamed, and never those of another role that got its name
    [Theory]
    [InlineData(DeletedItems.Exclude, "id-renamed", null, "id-present")]
    [InlineData(DeletedItems.Include, "id-renamed", null, "id-both", "id-present")]
    [InlineData(DeletedItems.Only, "id-renamed", null, "id-both")]
    [InlineData(DeletedItems.Include, "id-first-name", null, "id-both", "id-other")] // the other role, which got the first name
    [InlineData(DeletedItems.Include, "id-renamed id-first-name", null, "id-both", "id-other", "id-present")]
    [InlineData(DeletedItems.Include, "id-renamed", "ID-first-NAME", "id-both")] // both filters have to match
    [InlineData(DeletedItems.Include, "id-deleted", null)] // a deleted user still has this one
    [InlineData(DeletedItems.Include, "id-deleted id-unknown", null)]
    [InlineData(DeletedItems.Exclude, "id-deleted id-unknown id-renamed", null, "id-present")]
    public async Task ListUsersRequestSend_RoleIds_OnlyUsersWhoHaveOneOfThem(DeletedItems deleted, string roles, string? role, params string[] expected)
    {
        // arrange
        if (!await Load(x => x.Roles.WhereNotDeleted().AnyAsync(r => r.Name == "id-renamed", Ct))) // the cases use the same users
        {
            var renamedId = await AddRole("id-first-name");
            await Change(async x => (await x.Roles.WhereNotDeleted().AsTracking().SingleAsync(r => r.Id == renamedId, Ct)).Name = "id-renamed");
            var (otherId, deletedId) = (await AddRole("id-first-name"), await AddRole("id-deleted"));
            await GiveRole(await AddUserOnce("id-present"), renamedId);
            await GiveRole(await AddUserOnce("id-both"), renamedId);
            await GiveRole(await AddUserOnce("id-both"), otherId);
            await GiveRole(await AddUserOnce("id-other"), otherId);
            await GiveRole(await AddUserOnce("id-previous"), deletedId);
            foreach (var username in new[] { "id-both", "id-previous" }) await Send(new DeleteUserRequest { CurrentUser = _administrator, Id = await AddUserOnce(username) });
            (await Send(new DeleteRoleRequest { CurrentUser = TestCallers.Nobody, Id = deletedId })).IsSuccess.Should().BeTrue();
        }
        var ids = await Load(x => x.Roles.IncludingDeletedUnchecked().Where(r => r.Name.StartsWith("id-")).ToDictionaryAsync(r => r.Name, r => r.Id, Ct));
        var filter = new UsersFilter { Deleted = deleted, Role = role, RoleId = [.. roles.Split(' ').Select(x => ids.GetValueOrDefault(x, Guid.CreateVersion7()))] };

        // act
        var result = (await Send(new ListUsersRequest { CurrentUser = CallerWith(Permissions.Users.ReadAccess, Permissions.Users.ReadDeleted), Filter = filter, Pagination = new Pagination { IncludeTotalCount = true } })).Value;

        // assert
        result.Items.Select(x => x.Username).Should().Equal(expected);
        result.TotalCount.Should().Be(expected.Length);
    }

    [Theory]
    [InlineData(DeletedItems.Exclude, Permissions.Users.ReadDeleted, Permissions.Users.ReadAccess)]
    [InlineData(DeletedItems.Include, Permissions.Users.ReadAccess, Permissions.Users.ReadDeleted)]
    [InlineData(DeletedItems.Only, Permissions.Users.ReadAccess, Permissions.Users.ReadDeleted)]
    public async Task ListUsersRequestSend_RoleWithoutPermission_PermissionRequiredError(DeletedItems deleted, string permission, string missing)
    {
        foreach (var filter in new[] { new UsersFilter { Role = SystemRoles.Administrator.Name }, new UsersFilter { RoleId = [SystemRoles.Administrator.Id] } })
        {
            var request = new ListUsersRequest { CurrentUser = CallerWith(permission), Filter = filter with { Deleted = deleted } };
            (await Send(request)).Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().Contain(missing);
        }
    }

    // a unique index on the name allows this, because it only has the roles that aren't deleted
    [Fact]
    public async Task ListRolesRequestSend_NameOfDeletedRoleUsedAgain_Both()
    {
        // arrange
        var deletedId = await AddRole("same-name");
        await Send(new DeleteRoleRequest { CurrentUser = TestCallers.Nobody, Id = deletedId });
        var currentId = await AddRole("same-name");

        // act and assert
        (await ListRoles(DeletedItems.Include)).Should().BeEquivalentTo([deletedId, currentId]);
        (await ListRoles(DeletedItems.Exclude)).Should().Equal(currentId);
        (await ListRoles(DeletedItems.Only)).Should().Equal(deletedId);

        async Task<IEnumerable<Guid>> ListRoles(DeletedItems deleted) => (await Send(new ListRolesRequest { CurrentUser = CallerWith(Permissions.Roles.ReadDeleted), Filter = new RolesFilter { Deleted = deleted, Name = "same-name" } })).Value.Items.Select(x => x.Id);
    }

    [Fact]
    public async Task ListRolesRequestSend_DeletedOnAndBy_OnlyMatchingDeletedRoles()
    {
        // arrange
        await AddRole("filter-present");
        var (first, second) = (await AddRole("filter-first"), await AddRole("filter-second"));
        await Send(new DeleteRoleRequest { CurrentUser = TestCallers.Nobody, Id = first });
        await Task.Delay(20, Ct); // the clock can be less precise than the databases, which store all decimals
        await Send(new DeleteRoleRequest { CurrentUser = TestCallers.Nobody, Id = second });
        var all = (await Send(new ListRolesRequest { CurrentUser = _administrator, Filter = new RolesFilter { Deleted = DeletedItems.Only, NameContains = "filter-" } })).Value.Items;
        var (firstOn, secondOn) = (all.Single(x => x.Id == first).Deleted!.On, all.Single(x => x.Id == second).Deleted!.On);
        var by = all.First().Deleted!.By;
        firstOn.Should().BeBefore(secondOn);

        // act and assert
        foreach (var deleted in new[] { DeletedItems.Include, DeletedItems.Only })
        {
            (await Names(new() { Deleted = deleted, DeletedOnMin = firstOn })).Should().BeEquivalentTo("filter-first", "filter-second"); // not the one that isn't deleted
            (await Names(new() { Deleted = deleted, DeletedOnMin = firstOn.AddTicks(1) })).Should().BeEquivalentTo("filter-second");
            (await Names(new() { Deleted = deleted, DeletedOnMax = firstOn })).Should().BeEquivalentTo("filter-first");
            (await Names(new() { Deleted = deleted, DeletedOnMax = firstOn.AddTicks(-1) })).Should().BeEmpty();
            (await Names(new() { Deleted = deleted, DeletedOnMin = secondOn, DeletedOnMax = firstOn })).Should().BeEmpty();
            (await Names(new() { Deleted = deleted, DeletedById = [by.Id, Guid.CreateVersion7()] })).Should().BeEquivalentTo("filter-first", "filter-second");
            (await Names(new() { Deleted = deleted, DeletedById = [Guid.CreateVersion7()] })).Should().BeEmpty();
            (await Names(new() { Deleted = deleted, DeletedByTypeKey = [by.Type.Key, "user"] })).Should().BeEquivalentTo("filter-first", "filter-second");
            (await Names(new() { Deleted = deleted, DeletedByTypeKey = ["ctry"] })).Should().BeEmpty();
        }

        async Task<IEnumerable<string>> Names(RolesFilter filter) => (await Send(new ListRolesRequest { CurrentUser = _administrator, Filter = filter with { NameContains = "filter-" } })).Value.Items.Select(x => x.Name);
    }

    // the same on every database: the ones that aren't deleted have no date, which is before all dates
    [Fact]
    public async Task ListRolesRequestSend_OrderedByDeletedOn_NotDeletedFirstOrLast()
    {
        // arrange
        var (first, present, second) = (await AddRole("order-1"), await AddRole("order-2"), await AddRole("order-3"));
        await Send(new DeleteRoleRequest { CurrentUser = TestCallers.Nobody, Id = first });
        await Task.Delay(20, Ct);
        await Send(new DeleteRoleRequest { CurrentUser = TestCallers.Nobody, Id = second });

        // act and assert
        (await Ids(ascending: true)).Should().Equal(present, first, second);
        (await Ids(ascending: false)).Should().Equal(second, first, present);

        async Task<IEnumerable<Guid>> Ids(bool ascending) => (await Send(new ListRolesRequest
        {
            CurrentUser = _administrator,
            Filter = new RolesFilter { Deleted = DeletedItems.Include, NameContains = "order-" },
            OrderingMethod = new() { OrderBy = [new() { Ascending = ascending, Property = RolesOrderingProperty.DeletedOn }] },
        })).Value.Items.Select(x => x.Id);
    }

    // so an integration that asks what was modified gets what was deleted at the right moment
    [Fact]
    public async Task ListRequestsSend_DeletedItems_ModifiedAndDeletedAtTheSameMoment()
    {
        await AddUserOnce("moment-deleted", delete: true);
        var user = (await Send(new ListUsersRequest { CurrentUser = _administrator, Filter = new UsersFilter { Deleted = DeletedItems.Only, Username = "moment-deleted" } })).Value.Items.Should().ContainSingle().Which;
        var person = (await Send(new ListPeopleRequest { CurrentUser = _administrator, Filter = new PeopleFilter { Deleted = DeletedItems.Only, Id = [user.PersonId] } })).Value.Items.Should().ContainSingle().Which;

        user.Modified.On.Should().Be(user.Deleted!.On);
        person.Modified.On.Should().Be(person.Deleted!.On).And.Be(user.Deleted.On);
        person.Deleted.By.Should().BeEquivalentTo(person.Modified.By);
    }

    [Theory]
    [InlineData(DeletedItems.Include)]
    [InlineData(DeletedItems.Only)]
    public async Task RequestsSend_WithoutPermission_SameErrorWhetherOrNotTheItemExists(DeletedItems deleted)
    {
        // arrange
        var users = new[] { await AddUserOnce($"denied-{deleted}", delete: true), await AddUserOnce($"denied-present-{deleted}"), Guid.CreateVersion7() };
        var people = new[] { await PersonIdOf(users[0]), await PersonIdOf(users[1]), Guid.CreateVersion7() };
        var roles = new[] { await AddRole($"denied-{deleted}"), await AddRole($"denied-present-{deleted}"), Guid.CreateVersion7() };
        (await Send(new DeleteRoleRequest { CurrentUser = TestCallers.Nobody, Id = roles[0] })).IsSuccess.Should().BeTrue();
        var caller = new CurrentUser(Id: Guid.CreateVersion7(), Username: "caller", Permissions: Permissions.All.Except([Permissions.Users.ReadDeleted, Permissions.People.ReadDeleted, Permissions.Roles.ReadDeleted]).ToHashSet());

        // act and assert
        List<Error> errors = [(await Send(new ListUsersRequest { CurrentUser = caller, Filter = new() { Deleted = deleted } })).Error];
        foreach (var id in users) errors.Add((await Send(new GetUserByIdRequest { CurrentUser = caller, Deleted = deleted, Id = id })).Error);
        AssertSame(Permissions.Users.ReadDeleted);

        errors = [(await Send(new ListPeopleRequest { CurrentUser = caller, Filter = new() { Deleted = deleted } })).Error];
        foreach (var id in people) errors.Add((await Send(new GetPersonByIdRequest { CurrentUser = caller, Deleted = deleted, Id = id })).Error);
        errors.Add((await Send(new GetPersonByIdRequest { CurrentUser = caller with { PersonId = people[1] }, Deleted = deleted, Id = people[1] })).Error); // also for their own person
        AssertSame(Permissions.People.ReadDeleted);

        errors = [(await Send(new ListRolesRequest { CurrentUser = caller, Filter = new() { Deleted = deleted } })).Error];
        foreach (var id in roles) errors.Add((await Send(new GetRoleByIdRequest { CurrentUser = caller, Deleted = deleted, Id = id })).Error);
        AssertSame(Permissions.Roles.ReadDeleted);

        void AssertSame(string permission) => errors.Should().AllSatisfy(x => x.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().Be($"This requires the permission '{permission}'"));
    }

    [Fact]
    public async Task GetUserByIdRequestSend_Deleted_OnlyReturnedWhenRequested()
    {
        var (deletedId, presentId) = (await AddUserOnce("get-deleted", delete: true), await AddUserOnce("get-present"));

        (await Get(deletedId, DeletedItems.Exclude)).Error.Should().BeOfType<NotFoundError>();
        foreach (var deleted in new[] { DeletedItems.Include, DeletedItems.Only })
        {
            var user = (await Get(deletedId, deleted)).Value;
            user.Deleted.Should().NotBeNull();
            user.DisplayName.Should().Be("Name of get-deleted");
        }
        (await Get(presentId, DeletedItems.Include)).Value.Deleted.Should().BeNull();
        (await Get(presentId, DeletedItems.Only)).Error.Should().BeOfType<NotFoundError>();

        Task<Result<UserModel>> Get(Guid id, DeletedItems deleted) => Send(new GetUserByIdRequest { CurrentUser = CallerWith(Permissions.Users.ReadDeleted), Deleted = deleted, Id = id });
    }

    [Fact]
    public async Task GetPersonByIdRequestSend_Deleted_ContactDetailsOfTheMomentOfDeletion()
    {
        // arrange: one address and number are removed before the person is deleted
        var userId = await AddUserOnce("contact-details");
        var personId = await AddContactDetailsAndRemoveSome(userId);
        (await Send(new DeleteUserRequest { CurrentUser = _administrator, Id = userId })).IsSuccess.Should().BeTrue();

        // act
        var with = (await Get(Permissions.People.Read, Permissions.People.ReadDeleted, Permissions.People.ReadContactDetails)).Value;
        var without = (await Get(Permissions.People.Read, Permissions.People.ReadDeleted)).Value;

        // assert
        with.UserId.Should().Be(userId);
        with.EmailAddresses.Should().ContainSingle().Which.Address.Should().Be("kept@example.com");
        with.PhoneNumbers.Should().ContainSingle().Which.Number.Should().Be("+31612345678");
        without.DisplayName.Should().NotBeNull();
        without.EmailAddresses.Should().BeNull();
        without.PhoneNumbers.Should().BeNull();

        Task<Result<PersonModel>> Get(params string[] permissions) => Send(new GetPersonByIdRequest { CurrentUser = CallerWith(permissions), Deleted = DeletedItems.Include, Id = personId });
    }

    // the removed ones of a person who isn't deleted never show up, whatever is requested
    [Theory]
    [InlineData(DeletedItems.Exclude)]
    [InlineData(DeletedItems.Include)]
    public async Task GetPersonByIdRequestSend_NotDeleted_NoRemovedContactDetails(DeletedItems deleted)
    {
        var personId = await AddContactDetailsAndRemoveSome(await AddUserOnce($"not-deleted-{deleted}"));

        var person = (await Send(new GetPersonByIdRequest { CurrentUser = _administrator, Deleted = deleted, Id = personId })).Value;

        person.EmailAddresses.Should().ContainSingle().Which.Address.Should().Be("kept@example.com");
        person.PhoneNumbers.Should().ContainSingle().Which.Number.Should().Be("+31612345678");
    }

    [Fact]
    public async Task GetRoleByIdRequestSend_Deleted_PermissionsItHad()
    {
        // arrange: one permission is removed before the role is deleted
        var id = await AddRole("role-permissions", Permissions.Users.Read, Permissions.People.Read, Permissions.Countries.Read);
        await Change(async x =>
        {
            x.RolePermissions.Remove(await x.RolePermissions.WhereNotDeleted().SingleAsync(p => p.RoleId == id && p.Permission == Permissions.Countries.Read, Ct));
            (await x.Roles.WhereNotDeleted().AsTracking().SingleAsync(r => r.Id == id, Ct)).Version = Guid.NewGuid(); // covers its permissions, so it has to change with them
        });
        (await Send(new DeleteRoleRequest { CurrentUser = TestCallers.Nobody, Id = id })).IsSuccess.Should().BeTrue();

        // act
        var role = (await Send(new GetRoleByIdRequest { CurrentUser = CallerWith(Permissions.Roles.ReadDeleted), Deleted = DeletedItems.Include, Id = id })).Value;

        // assert
        role.Permissions.Should().Equal(Permissions.People.Read, Permissions.Users.Read);
        role.Deleted.Should().NotBeNull();
        (await Send(new GetRoleByIdRequest { CurrentUser = _administrator, Id = id })).Error.Should().BeOfType<NotFoundError>();
    }

    private static CurrentUser CallerWith(params string[] permissions) => new(Id: Guid.CreateVersion7(), Username: "caller", Permissions: permissions.ToHashSet());

    // the cases of a theory use the same users
    private async Task<Guid> AddUserOnce(string username, bool delete = false)
    {
        var existing = await Load(x => x.Users.IncludingDeletedUnchecked().Where(u => u.Username == username).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(Ct));
        if (existing != null) return existing.Value;

        var user = new User { Id = Guid.CreateVersion7(), Username = username, PersonId = Guid.CreateVersion7() };
        await Change(x =>
        {
            x.People.Add(new Person { Id = user.PersonId, DisplayName = $"Name of {username}" });
            x.Users.Add(user);
            return Task.CompletedTask;
        });
        if (delete) (await Send(new DeleteUserRequest { CurrentUser = _administrator, Id = user.Id })).IsSuccess.Should().BeTrue();
        return user.Id;
    }

    private Task<Guid> PersonIdOf(Guid userId) => Load(x => x.Users.IncludingDeletedUnchecked().Where(u => u.Id == userId).Select(u => u.PersonId).SingleAsync(Ct));

    private async Task<Guid> AddRole(string name, params string[] permissions)
    {
        var id = Guid.CreateVersion7();
        await Change(x =>
        {
            x.Roles.Add(new Role { Id = id, Name = name });
            x.RolePermissions.AddRange(permissions.Select(p => new RolePermission { Id = Guid.CreateVersion7(), RoleId = id, Permission = p }));
            return Task.CompletedTask;
        });
        return id;
    }

    private Task GiveRole(Guid userId, Guid roleId) => Change(x =>
    {
        x.UserRoles.Add(new UserRole { Id = Guid.CreateVersion7(), RoleId = roleId, UserId = userId });
        return Task.CompletedTask;
    });

    private async Task<Guid> AddContactDetailsAndRemoveSome(Guid userId)
    {
        var personId = await PersonIdOf(userId);
        await Change(async x =>
        {
            (await x.People.WhereNotDeleted().AsTracking().SingleAsync(p => p.Id == personId, Ct)).GivenName = "First"; // contact details can only be saved together with their person
            x.EmailAddresses.AddRange(NewEmailAddress("kept@example.com"), NewEmailAddress("removed@example.com"));
            x.PhoneNumbers.AddRange(NewPhoneNumber("+31612345678"), NewPhoneNumber("+31600000000"));
        });
        await Change(async x =>
        {
            (await x.People.WhereNotDeleted().AsTracking().SingleAsync(p => p.Id == personId, Ct)).GivenName = "Second";
            x.EmailAddresses.Remove(await x.EmailAddresses.WhereNotDeleted().SingleAsync(e => e.PersonId == personId && e.Address == "removed@example.com", Ct));
            x.PhoneNumbers.Remove(await x.PhoneNumbers.WhereNotDeleted().SingleAsync(p => p.PersonId == personId && p.Number == "+31600000000", Ct));
        });
        return personId;

        EmailAddress NewEmailAddress(string address) => new() { Id = Guid.CreateVersion7(), PersonId = personId, Address = address };
        PhoneNumber NewPhoneNumber(string number) => new() { Id = Guid.CreateVersion7(), PersonId = personId, Number = number };
    }

    private async Task Change(Func<IApplicationDbContext, Task> change)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        await change(dbContext);
        await dbContext.SaveChangesAsync(Ct);
    }

    private async Task<T> Load<T>(Func<IApplicationDbContext, Task<T>> query)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<IApplicationDbContext>());
    }

    // each request gets its own scope, as in the Api
    private async Task<TResponse> Send<TRequest, TResponse>(DispatchR.Abstractions.Send.IRequest<TRequest, Task<TResponse>> request) where TRequest : class, DispatchR.Abstractions.Send.IRequest<TRequest, Task<TResponse>>
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request, Ct);
    }
}
