using AwesomeAssertions;
using Desic.Application.Common.Models;
using Desic.Application.Labels;
using Desic.Application.Labels.List;
using Desic.Domain.Labels;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Desic.Application.Tests.Unit.Labels;

public class ListLabelsRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private static readonly DateTime _on = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private readonly ListLabelsRequestHandler _handler;

    public ListLabelsRequestHandlerTests() : base(o => new(o))
    {
        // in another order than that of their ids, because the in-memory database returns items with equal dates in the order in which they were added
        DbContext.Labels.AddRange(
            new Label { Id = 3.ToGuid(), CreatedOn = _on.AddDays(1), ModifiedOn = _on.AddDays(5), Name = "Import of orders" },
            new Label { Id = 1.ToGuid(), CreatedOn = _on.AddDays(2), ModifiedOn = _on.AddDays(4), Name = "System" },
            new Label { Id = 2.ToGuid(), CreatedOn = _on.AddDays(1), ModifiedOn = _on.AddDays(5), Name = "Import" });
        DbContext.SaveChanges();
        _handler = new ListLabelsRequestHandler(NullLogger<ListLabelsRequestHandler>.Instance, DbContext);
    }

    [Fact]
    public async Task Handle_Defaults_AllOrderedByNameWithTheirValues()
    {
        var items = (await _handler.Handle(new ListLabelsRequest(), TestContext.Current.CancellationToken)).Value.Items;
        items.Select(x => x.Name).Should().Equal("Import", "Import of orders", "System");
        items.Last().Should().BeEquivalentTo(new LabelModel(DbContext.Labels.Single(x => x.Id == 1.ToGuid())));
    }

    [Theory]
    [InlineData(LabelsOrderingProperty.CreatedOn, true, "Import", "Import of orders", "System")] // the first two have the same date, so they are ordered by id
    [InlineData(LabelsOrderingProperty.CreatedOn, false, "System", "Import of orders", "Import")] // and then by id in the same direction
    [InlineData(LabelsOrderingProperty.Id, true, "System", "Import", "Import of orders")]
    [InlineData(LabelsOrderingProperty.ModifiedOn, true, "System", "Import", "Import of orders")]
    [InlineData(LabelsOrderingProperty.Name, false, "System", "Import of orders", "Import")]
    public async Task Handle_OrderedByProperty_ExpectedOrder(LabelsOrderingProperty property, bool ascending, params string[] expected)
        => (await ListNames(new ListLabelsRequest { OrderingMethod = new() { OrderBy = [new() { Ascending = ascending, Property = property }] } })).Should().Equal(expected);

    [Fact]
    public async Task Handle_Pagination_RequestedItemsAndTotalCount()
    {
        var result = await _handler.Handle(new ListLabelsRequest { Pagination = new Pagination { Count = 1, IncludeTotalCount = true, StartIndex = 1 } }, TestContext.Current.CancellationToken);
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(3.ToGuid());
        result.Value.TotalCount.Should().Be(3);
    }

    [Fact]
    public async Task Handle_Filters_OnlyMatchingItems()
    {
        (await ListNames(new ListLabelsRequest { Filter = new LabelsFilter { Id = [1.ToGuid()] } })).Should().Equal("System");
        (await ListNames(new ListLabelsRequest { Filter = new LabelsFilter { CreatedOnMin = _on.AddDays(2) } })).Should().Equal("System");
        (await ListNames(new ListLabelsRequest { Filter = new LabelsFilter { Name = "Import" } })).Should().Equal("Import");
        (await ListNames(new ListLabelsRequest { Filter = new LabelsFilter { NameContains = "IMPORT" } })).Should().Equal("Import", "Import of orders");
    }

    private async Task<IEnumerable<string>> ListNames(ListLabelsRequest request) => (await _handler.Handle(request, TestContext.Current.CancellationToken)).Value.Items.Select(x => x.Name);
}
