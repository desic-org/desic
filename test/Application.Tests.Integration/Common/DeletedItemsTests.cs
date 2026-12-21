using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common.Interfaces;
using Desic.Application.Common.Models;
using Desic.Application.People;
using Desic.Application.People.List;
using Desic.Application.Roles;
using Desic.Application.Roles.Delete;
using Desic.Application.Roles.List;
using Desic.Application.Users;
using Desic.Application.Users.Current;
using Desic.Application.Users.Delete;
using Desic.Application.Users.List;
using Desic.Domain.Authorization;
using Desic.Domain.People;
using Desic.Domain.Roles;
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

    // a unique index on the name allows this, because it only has the roles that aren't deleted
    [Fact]
    public async Task ListRolesRequestSend_NameOfDeletedRoleUsedAgain_Both()
    {
        // arrange
        var deletedId = await AddRole("same-name");
        await Send(new DeleteRoleRequest { Id = deletedId });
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
        await Send(new DeleteRoleRequest { Id = first });
        await Task.Delay(20, Ct); // the clock can be less precise than the databases, which store all decimals
        await Send(new DeleteRoleRequest { Id = second });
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
        await Send(new DeleteRoleRequest { Id = first });
        await Task.Delay(20, Ct);
        await Send(new DeleteRoleRequest { Id = second });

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
    public async Task ListRequestsSend_WithoutPermission_PermissionRequiredError(DeletedItems deleted)
    {
        var caller = new CurrentUser(Id: Guid.CreateVersion7(), Username: "caller", Permissions: Permissions.All.Except([Permissions.Users.ReadDeleted, Permissions.People.ReadDeleted, Permissions.Roles.ReadDeleted]).ToHashSet());

        (await Send(new ListUsersRequest { CurrentUser = caller, Filter = new() { Deleted = deleted } })).Error.Should().BeOfType<PermissionRequiredError>();
        (await Send(new ListPeopleRequest { CurrentUser = caller, Filter = new() { Deleted = deleted } })).Error.Should().BeOfType<PermissionRequiredError>();
        (await Send(new ListRolesRequest { CurrentUser = caller, Filter = new() { Deleted = deleted } })).Error.Should().BeOfType<PermissionRequiredError>();
    }

    private static CurrentUser CallerWith(params string[] permissions) => new(Id: Guid.CreateVersion7(), Username: "caller", Permissions: permissions.ToHashSet());

    // the cases of a theory use the same users
    private async Task<Guid> AddUserOnce(string username, bool delete = false)
    {
        var existing = await Load(x => x.Users.IgnoreQueryFilters().Where(u => u.Username == username).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(Ct));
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

    private async Task<Guid> AddRole(string name)
    {
        var id = Guid.CreateVersion7();
        await Change(x =>
        {
            x.Roles.Add(new Role { Id = id, Name = name });
            return Task.CompletedTask;
        });
        return id;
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
