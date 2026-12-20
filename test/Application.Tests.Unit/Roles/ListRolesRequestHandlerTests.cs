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
    private readonly ListRolesRequestHandler _handler;

    public ListRolesRequestHandlerTests() : base(o => new(o))
    {
        DbContext.Roles.AddRange(new Role { Id = 1.ToGuid(), Name = "Viewer" }, new Role { Id = 2.ToGuid(), Name = "Editor" }, new Role { Id = 3.ToGuid(), Name = "Editor in chief" });
        DbContext.SaveChanges();
        _handler = new ListRolesRequestHandler(NullLogger<ListRolesRequestHandler>.Instance, DbContext);
    }

    [Fact]
    public async Task Handle_Defaults_AllOrderedByName() => (await ListNames(new ListRolesRequest())).Should().Equal("Editor", "Editor in chief", "Viewer");

    [Fact]
    public async Task Handle_OrderedById_AllOrderedById()
        => (await ListNames(new ListRolesRequest { OrderingMethod = new OrderingMethod<RolesOrderingProperty> { OrderBy = [new() { Property = RolesOrderingProperty.Id }] } })).Should().Equal("Viewer", "Editor", "Editor in chief");

    [Fact]
    public async Task Handle_Pagination_RequestedItemsAndTotalCount()
    {
        var result = await _handler.Handle(new ListRolesRequest { Pagination = new Pagination { Count = 1, IncludeTotalCount = true, StartIndex = 1 } }, TestContext.Current.CancellationToken);
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(3.ToGuid());
        result.Value.TotalCount.Should().Be(3);
    }

    [Fact]
    public async Task Handle_Filters_OnlyMatchingItems()
    {
        (await ListNames(new ListRolesRequest { Filter = new RolesFilter { Id = [1.ToGuid()] } })).Should().Equal("Viewer");
        (await ListNames(new ListRolesRequest { Filter = new RolesFilter { Name = "Editor" } })).Should().Equal("Editor");
        (await ListNames(new ListRolesRequest { Filter = new RolesFilter { NameContains = "EDITOR" } })).Should().Equal("Editor", "Editor in chief");
    }

    private async Task<IEnumerable<string>> ListNames(ListRolesRequest request) => (await _handler.Handle(request, TestContext.Current.CancellationToken)).Value.Items.Select(x => x.Name);
}
