using AwesomeAssertions;
using Desic.Application.Common.Models;
using Desic.Application.Processes;
using Desic.Application.Processes.List;
using Desic.Domain.Processes;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Desic.Application.Tests.Unit.Processes;

public class ListProcessesRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private static readonly DateTime _on = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private readonly ListProcessesRequestHandler _handler;

    public ListProcessesRequestHandlerTests() : base(o => new(o))
    {
        // each order is another one
        DbContext.Processes.AddRange(
            new Process { Id = 4.ToGuid(), CreatedOn = _on.AddDays(1), ModifiedOn = _on.AddDays(6), Name = "Not started" },
            new Process { Id = 1.ToGuid(), CreatedOn = _on.AddDays(3), ModifiedOn = _on.AddDays(5), Name = "Completed", StartedOn = _on.AddDays(3), CompletedOn = _on.AddDays(9) },
            new Process { Id = 3.ToGuid(), CreatedOn = _on.AddDays(2), ModifiedOn = _on.AddDays(8), Name = "Failed", StartedOn = _on.AddDays(4), FailedOn = _on.AddDays(8), Message = "error" },
            new Process { Id = 2.ToGuid(), CreatedOn = _on.AddDays(4), ModifiedOn = _on.AddDays(7), Name = "Started", StartedOn = _on.AddDays(2) });
        DbContext.SaveChanges();
        _handler = new ListProcessesRequestHandler(NullLogger<ListProcessesRequestHandler>.Instance, DbContext);
    }

    [Fact]
    public async Task Handle_Defaults_AllOrderedByNameWithTheirValues()
    {
        var items = (await _handler.Handle(new ListProcessesRequest(), TestContext.Current.CancellationToken)).Value.Items;
        items.Select(x => x.Name).Should().Equal("Completed", "Failed", "Not started", "Started");
        items.ElementAt(1).Should().BeEquivalentTo(new ProcessModel(DbContext.Processes.Single(x => x.Id == 3.ToGuid())));
    }

    [Theory]
    [InlineData(ProcessesOrderingProperty.CreatedOn, true, "Not started", "Failed", "Completed", "Started")]
    [InlineData(ProcessesOrderingProperty.EndedOn, true, "Started", "Not started", "Failed", "Completed")] // the first two have no end, so they are ordered by id
    [InlineData(ProcessesOrderingProperty.EndedOn, false, "Completed", "Failed", "Not started", "Started")]
    [InlineData(ProcessesOrderingProperty.Id, true, "Completed", "Started", "Failed", "Not started")]
    [InlineData(ProcessesOrderingProperty.ModifiedOn, true, "Completed", "Not started", "Started", "Failed")]
    [InlineData(ProcessesOrderingProperty.Name, false, "Started", "Not started", "Failed", "Completed")]
    [InlineData(ProcessesOrderingProperty.StartedOn, true, "Not started", "Started", "Completed", "Failed")]
    [InlineData(ProcessesOrderingProperty.StartedOn, false, "Failed", "Completed", "Started", "Not started")]
    public async Task Handle_OrderedByProperty_ExpectedOrder(ProcessesOrderingProperty property, bool ascending, params string[] expected)
        => (await ListNames(new ListProcessesRequest { OrderingMethod = new() { OrderBy = [new() { Ascending = ascending, Property = property }] } })).Should().Equal(expected);

    [Fact]
    public async Task Handle_Pagination_RequestedItemsAndTotalCount()
    {
        var result = await _handler.Handle(new ListProcessesRequest { Pagination = new Pagination { Count = 1, IncludeTotalCount = true, StartIndex = 1 } }, TestContext.Current.CancellationToken);
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(3.ToGuid());
        result.Value.TotalCount.Should().Be(4);
    }

    [Fact]
    public async Task Handle_Filters_OnlyMatchingItems()
    {
        (await ListNames(new ListProcessesRequest { Filter = new ProcessesFilter { Id = [1.ToGuid()] } })).Should().Equal("Completed");
        (await ListNames(new ListProcessesRequest { Filter = new ProcessesFilter { CreatedOnMin = _on.AddDays(4) } })).Should().Equal("Started");
        (await ListNames(new ListProcessesRequest { Filter = new ProcessesFilter { Name = "Started" } })).Should().Equal("Started");
        (await ListNames(new ListProcessesRequest { Filter = new ProcessesFilter { NameContains = "STARTED" } })).Should().Equal("Not started", "Started");
        (await ListNames(new ListProcessesRequest { Filter = new ProcessesFilter { StartedOnMax = _on.AddDays(3) } })).Should().Equal("Completed", "Started"); // including the moment itself, and without what didn't start
        (await ListNames(new ListProcessesRequest { Filter = new ProcessesFilter { StartedOnMin = _on.AddDays(3) } })).Should().Equal("Completed", "Failed");
        (await ListNames(new ListProcessesRequest { Filter = new ProcessesFilter { Status = ProcessStatus.Failed } })).Should().Equal("Failed");
    }

    private async Task<IEnumerable<string>> ListNames(ListProcessesRequest request) => (await _handler.Handle(request, TestContext.Current.CancellationToken)).Value.Items.Select(x => x.Name);
}
