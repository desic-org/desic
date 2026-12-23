using AwesomeAssertions;
using Desic.Application.Common.Models;
using Desic.Application.Roles;
using Desic.Application.Roles.List;
using Desic.Domain.Roles;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Desic.Application.Tests.Unit.Roles;

public class ListRolesRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private static readonly DateTime _on = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private readonly ListRolesRequestHandler _handler;

    public ListRolesRequestHandlerTests() : base(o => new(o))
    {
        // in another order than that of their ids, because the in-memory database returns items with equal dates in the order in which they were added
        DbContext.Roles.AddRange(
            new Role { Id = 3.ToGuid(), CreatedOn = _on.AddDays(1), ModifiedOn = _on.AddDays(5), Name = "Editor in chief" },
            new Role { Id = 1.ToGuid(), CreatedOn = _on.AddDays(2), ModifiedOn = _on.AddDays(4), Name = "Viewer" },
            new Role { Id = 2.ToGuid(), CreatedOn = _on.AddDays(1), ModifiedOn = _on.AddDays(5), Name = "Editor" });
        DbContext.SaveChanges();
        _handler = new ListRolesRequestHandler(NullLogger<ListRolesRequestHandler>.Instance, DbContext);
    }

    [Fact]
    public async Task Handle_Defaults_AllOrderedByName() => (await ListNames(new ListRolesRequest { CurrentUser = TestCallers.Nobody })).Should().Equal("Editor", "Editor in chief", "Viewer");

    [Theory]
    [InlineData(RolesOrderingProperty.CreatedOn, true, "Editor", "Editor in chief", "Viewer")] // the first two have the same date, so they are ordered by id
    [InlineData(RolesOrderingProperty.CreatedOn, false, "Viewer", "Editor in chief", "Editor")] // and then by id in the same direction
    [InlineData(RolesOrderingProperty.Id, true, "Viewer", "Editor", "Editor in chief")]
    [InlineData(RolesOrderingProperty.ModifiedOn, true, "Viewer", "Editor", "Editor in chief")]
    [InlineData(RolesOrderingProperty.ModifiedOn, false, "Editor in chief", "Editor", "Viewer")]
    [InlineData(RolesOrderingProperty.Name, false, "Viewer", "Editor in chief", "Editor")]
    public async Task Handle_OrderedByProperty_ExpectedOrder(RolesOrderingProperty property, bool ascending, params string[] expected)
        => (await ListNames(new ListRolesRequest { CurrentUser = TestCallers.Nobody, OrderingMethod = new() { OrderBy = [new() { Ascending = ascending, Property = property }] } })).Should().Equal(expected);

    [Fact]
    public async Task Handle_Defaults_ViewsWithCreatedAndModified()
    {
        var items = (await _handler.Handle(new ListRolesRequest { CurrentUser = TestCallers.Nobody }, TestContext.Current.CancellationToken)).Value.Items;

        items.Last().Should().BeEquivalentTo(new RoleView(DbContext.Roles.Single(x => x.Id == 1.ToGuid())) { Name = "Viewer" });
        (items.Last().Created.On, items.Last().Modified.On).Should().Be((_on.AddDays(2), _on.AddDays(4)));
    }

    [Fact]
    public async Task Handle_Pagination_RequestedItemsAndTotalCount()
    {
        var result = await _handler.Handle(new ListRolesRequest { CurrentUser = TestCallers.Nobody, Pagination = new Pagination { Count = 1, IncludeTotalCount = true, StartIndex = 1 } }, TestContext.Current.CancellationToken);
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(3.ToGuid());
        result.Value.TotalCount.Should().Be(3);
    }

    [Fact]
    public async Task Handle_Filters_OnlyMatchingItems()
    {
        (await ListNames(new ListRolesRequest { CurrentUser = TestCallers.Nobody, Filter = new RolesFilter { Id = [1.ToGuid()] } })).Should().Equal("Viewer");
        (await ListNames(new ListRolesRequest { CurrentUser = TestCallers.Nobody, Filter = new RolesFilter { Name = "Editor" } })).Should().Equal("Editor");
        (await ListNames(new ListRolesRequest { CurrentUser = TestCallers.Nobody, Filter = new RolesFilter { NameContains = "EDITOR" } })).Should().Equal("Editor", "Editor in chief");
    }

    private async Task<IEnumerable<string>> ListNames(ListRolesRequest request) => (await _handler.Handle(request, TestContext.Current.CancellationToken)).Value.Items.Select(x => x.Name);
}
