using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common.Models;
using Desic.Application.Users;
using Desic.Application.Users.Current;
using Desic.Application.Users.List;
using Desic.Domain.Authorization;
using Desic.Domain.People;
using Desic.Domain.Roles;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;

namespace Desic.Application.Tests.Unit.Users.List;

public class ListUsersRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private static readonly DateTime _createdOn = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private readonly ListUsersRequestHandler _handler;

    public ListUsersRequestHandlerTests() : base(o => new(o))
    {
        DbContext.Users.AddRange(
            new User { PersonId = 11.ToGuid(), Id = 1.ToGuid(), CreatedOn = _createdOn.AddDays(2), ModifiedOn = _createdOn.AddDays(5), IsActive = true, Username = "carol" },
            new User { PersonId = 12.ToGuid(), Id = 2.ToGuid(), CreatedOn = _createdOn.AddDays(1), ModifiedOn = _createdOn.AddDays(3), IsActive = false, Username = "alice" },
            new User { PersonId = 13.ToGuid(), Id = 3.ToGuid(), CreatedOn = _createdOn, ModifiedOn = _createdOn.AddDays(4), IsActive = true, Username = "carol.ann" });
        DbContext.People.AddRange(new Person { Id = 11.ToGuid(), DisplayName = "Carol Display" }, new Person { Id = 12.ToGuid(), DisplayName = "Alice Display" }, new Person { Id = 13.ToGuid() }); // the third has no display name
        DbContext.SaveChanges();
        _handler = new ListUsersRequestHandler(NullLogger<ListUsersRequestHandler>.Instance, DbContext);
    }

    [Fact]
    public async Task Handle_Defaults_AllOrderedByUsername() => (await ListUsernames(new() { CurrentUser = TestCallers.Nobody })).Should().Equal("alice", "carol", "carol.ann");

    [Fact]
    public async Task Handle_Defaults_DisplayNamesOfPeopleInOrderAndNullWithoutDisplayName()
    {
        var items = (await _handler.Handle(new ListUsersRequest { CurrentUser = TestCallers.Nobody }, TestContext.Current.CancellationToken)).Value.Items;

        items.Select(x => x.DisplayName).Should().Equal("Alice Display", "Carol Display", null);
        items.Select(x => x.PersonId).Should().Equal(12.ToGuid(), 11.ToGuid(), 13.ToGuid());
    }

    [Theory]
    [InlineData(UsersOrderingProperty.CreatedOn, "carol.ann", "alice", "carol")]
    [InlineData(UsersOrderingProperty.Id, "carol", "alice", "carol.ann")]
    [InlineData(UsersOrderingProperty.IsActive, "alice", "carol", "carol.ann")]
    [InlineData(UsersOrderingProperty.ModifiedOn, "alice", "carol.ann", "carol")]
    [InlineData(UsersOrderingProperty.Username, "alice", "carol", "carol.ann")]
    public async Task Handle_OrderedByProperty_ExpectedOrder(UsersOrderingProperty property, params string[] expected)
        => (await ListUsernames(new ListUsersRequest { CurrentUser = TestCallers.Nobody, OrderingMethod = new() { OrderBy = [new() { Property = property }] } })).Should().Equal(expected);

    [Fact]
    public async Task Handle_OrderedByTwoProperties_SecondUsedForEqualValuesOfFirst()
    {
        var orderingMethod = new OrderingMethod<UsersOrderingProperty> { OrderBy = [new() { Ascending = false, Property = UsersOrderingProperty.IsActive }, new() { Property = UsersOrderingProperty.CreatedOn }] };
        (await ListUsernames(new ListUsersRequest { CurrentUser = TestCallers.Nobody, OrderingMethod = orderingMethod })).Should().Equal("carol.ann", "carol", "alice");
    }

    [Fact]
    public async Task Handle_Pagination_RequestedItemsAndTotalCount()
    {
        var result = await _handler.Handle(new ListUsersRequest { CurrentUser = TestCallers.Nobody, Pagination = new Pagination { Count = 1, IncludeTotalCount = true, StartIndex = 1 } }, TestContext.Current.CancellationToken);
        result.Value.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(new UserView(DbContext.Users.Single(x => x.Id == 1.ToGuid())) { IsActive = true, Username = "carol", PersonId = 11.ToGuid(), DisplayName = "Carol Display" });
        result.Value.TotalCount.Should().Be(3);
    }

    [Fact]
    public async Task Handle_Filters_OnlyMatchingItems()
    {
        (await ListUsernames(new ListUsersRequest { CurrentUser = TestCallers.Nobody, Filter = new UsersFilter { Id = [1.ToGuid()] } })).Should().Equal("carol");
        (await ListUsernames(new ListUsersRequest { CurrentUser = TestCallers.Nobody, Filter = new UsersFilter { IsActive = false } })).Should().Equal("alice");
        (await ListUsernames(new ListUsersRequest { CurrentUser = TestCallers.Nobody, Filter = new UsersFilter { Username = "carol" } })).Should().Equal("carol");
        (await ListUsernames(new ListUsersRequest { CurrentUser = TestCallers.Nobody, Filter = new UsersFilter { UsernameContains = "CAROL" } })).Should().Equal("carol", "carol.ann");
        (await ListUsernames(new ListUsersRequest { CurrentUser = TestCallers.Nobody, Filter = new UsersFilter { IsActive = false, UsernameContains = "carol" } })).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Editors", null, "alice", "carol")]
    [InlineData("Editors", true, "carol")] // together with another filter
    [InlineData("Support", null, "carol")]
    [InlineData("Empty", null)]
    [InlineData("Unknown", null)]
    public async Task Handle_Role_OnlyUsersWhoHaveIt(string role, bool? isActive, params string[] expected)
    {
        await AddRoles();
        (await ListUsernames(new ListUsersRequest { CurrentUser = CallerWith(Permissions.Users.ReadAccess), Filter = new UsersFilter { IsActive = isActive, Role = role } })).Should().Equal(expected);
    }

    // role 21 is Editors (alice and carol), 22 Support (carol) and 23 Empty (nobody); 24 doesn't exist
    [Theory]
    [InlineData(new[] { 21 }, null, "alice", "carol")]
    [InlineData(new[] { 22 }, null, "carol")]
    [InlineData(new[] { 23 }, null)]
    [InlineData(new[] { 24 }, null)]
    [InlineData(new[] { 21, 22 }, null, "alice", "carol")] // one of them is enough, and carol is there once
    [InlineData(new[] { 24, 22, 22 }, null, "carol")]
    [InlineData(new[] { 21 }, "Support", "carol")] // both filters have to match
    [InlineData(new[] { 22 }, "Unknown")]
    public async Task Handle_RoleId_OnlyUsersWhoHaveOneOfThem(int[] roleIds, string? role, params string[] expected)
    {
        await AddRoles();
        (await ListUsernames(new ListUsersRequest { CurrentUser = CallerWith(Permissions.Users.ReadAccess), Filter = new UsersFilter { Role = role, RoleId = [.. roleIds.Select(x => x.ToGuid())] } })).Should().Equal(expected);
    }

    private Task AddRoles()
    {
        DbContext.Roles.AddRange(new Role { Id = 21.ToGuid(), Name = "Editors" }, new Role { Id = 22.ToGuid(), Name = "Support" }, new Role { Id = 23.ToGuid(), Name = "Empty" });
        DbContext.UserRoles.AddRange(NewUserRole(31, userId: 1, roleId: 21), NewUserRole(32, userId: 2, roleId: 21), NewUserRole(33, userId: 1, roleId: 22));
        return DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        static UserRole NewUserRole(int id, int userId, int roleId) => new() { Id = id.ToGuid(), RoleId = roleId.ToGuid(), UserId = userId.ToGuid() };
    }

    // also for a role that doesn't exist, which would otherwise show which names and ids do
    [Theory]
    [InlineData("Unknown", null)]
    [InlineData(null, 24)]
    public async Task Handle_RoleWithoutPermissionToReadAccess_PermissionRequiredError(string? role, int? roleId)
    {
        var filter = new UsersFilter { Role = role, RoleId = roleId is { } id ? [id.ToGuid()] : null };
        var request = new ListUsersRequest { CurrentUser = CallerWith([.. Permissions.All.Except([Permissions.Users.ReadAccess])]), Filter = filter };
        (await _handler.Handle(request, TestContext.Current.CancellationToken)).Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().Contain(Permissions.Users.ReadAccess);
    }

    // not with the database of the other tests, since that may already return the users ordered by id
    [Fact]
    public void OrderBy_EqualValues_OrderedById()
    {
        var users = Enumerable.Range(1, 3).Reverse().Select(x => new User { PersonId = Guid.CreateVersion7(), Id = x.ToGuid(), Username = $"user-{x}" }).AsQueryable();
        users.OrderBy(new OrderingMethod<UsersOrderingProperty> { OrderBy = [new() { Property = UsersOrderingProperty.IsActive }] }).Select(x => x.Username).Should().Equal("user-1", "user-2", "user-3");
    }

    // docs/users-and-permissions.md, "Deleted Items": every request for deleted items is logged
    [Fact]
    public async Task Handle_DeletedAndRoleWithoutPermissions_RefusedAndLogged()
    {
        var logger = new FakeLogger<ListUsersRequestHandler>();
        var request = new ListUsersRequest { CurrentUser = CallerWith(), Filter = new UsersFilter { Deleted = DeletedItems.Include, Role = "Editors" } };

        (await new ListUsersRequestHandler(logger, DbContext).Handle(request, TestContext.Current.CancellationToken)).Error.Should().BeOfType<PermissionRequiredError>();

        logger.LatestRecord.Message.Should().Contain("may not read deleted User records");
    }

    private static CurrentUser CallerWith(params string[] permissions) => new(Id: Guid.CreateVersion7(), Username: "caller", Permissions: permissions.ToHashSet());

    private async Task<IEnumerable<string>> ListUsernames(ListUsersRequest request) => (await _handler.Handle(request, TestContext.Current.CancellationToken)).Value.Items.Select(x => x.Username);
}
