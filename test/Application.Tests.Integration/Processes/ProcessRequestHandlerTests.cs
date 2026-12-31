using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Processes;
using Desic.Application.Processes.Get;
using Desic.Application.Processes.List;
using Desic.Domain.Processes;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Processes;

public class ProcessRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly bool[] _emptyOrFilled = [false, true];
    private static readonly DateTime _on = new(2026, 12, 9, 15, 5, 0, DateTimeKind.Utc);

    [Fact]
    public async Task GetProcessByIdRequestSend_SeedingProcess_AllValuesWithDatesInUtc()
    {
        var id = await Run<IApplicationDbContext, Guid>(x => x.Processes.WhereNotDeleted().Where(x => x.Name.StartsWith("Seed Application Database")).Select(x => x.Id).SingleAsync(TestContext.Current.CancellationToken)); // the other tests add processes too

        var process = (await Get(id)).Value;

        process.Name.Should().StartWith("Seed Application Database");
        process.Status.Should().Be(ProcessStatus.Completed);
        process.StartedOn!.Value.Kind.Should().Be(DateTimeKind.Utc);
        process.EndedOn!.Value.Kind.Should().Be(DateTimeKind.Utc);
        process.EndedOn.Should().Be(process.CompletedOn).And.BeOnOrAfter(process.StartedOn.Value);
        (process.FailedOn, process.Message).Should().Be((null, null));
    }

    [Fact]
    public async Task GetProcessByIdRequestSend_UnknownId_NotFoundError()
        => (await Get(Guid.CreateVersion7())).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Process);

    // the filter is written for the database and the status for the code, so they have to agree for every combination of the dates, also for those that the seeding never makes
    [Fact]
    public async Task ListProcessesRequestSend_Status_ExactlyTheProcessesWithThisStatus()
    {
        // arrange
        var processes = (from started in _emptyOrFilled
                         from completed in _emptyOrFilled
                         from failed in _emptyOrFilled
                         select NewProcess($"status {(started ? "S" : "-")}{(completed ? "C" : "-")}{(failed ? "F" : "-")}", started ? _on : null, completed ? _on.AddHours(1) : null, failed ? _on.AddHours(2) : null)).ToList();
        processes.Should().HaveCount(8);
        await Add(processes);

        // act and assert
        foreach (var status in Enum.GetValues<ProcessStatus>())
        {
            var items = (await List(new ProcessesFilter { NameContains = "status ", Status = status })).ToList();
            items.Should().NotBeEmpty().And.OnlyContain(x => x.Status == status, because: $"{status}");
            items.Select(x => x.Name).Should().BeEquivalentTo(processes.Where(x => x.Status == status).Select(x => x.Name), because: $"{status}");
        }
    }

    [Fact]
    public async Task ListProcessesRequestSend_StartedOnTheBoundary_Included()
    {
        await Add([NewProcess("boundary before", _on.AddTicks(-1)), NewProcess("boundary exact", _on), NewProcess("boundary after", _on.AddTicks(1)), NewProcess("boundary none", null)]);

        (await List(new ProcessesFilter { NameContains = "boundary ", StartedOnMin = _on })).Select(x => x.Name).Should().BeEquivalentTo("boundary exact", "boundary after");
        (await List(new ProcessesFilter { NameContains = "boundary ", StartedOnMax = _on })).Select(x => x.Name).Should().BeEquivalentTo("boundary exact", "boundary before");
    }

    // the order is written for the database and the value for the code, as with the status
    [Fact]
    public async Task ListProcessesRequestSend_OrderedByEndedOn_OrderOfTheReturnedValues()
    {
        await Add([
            NewProcess("ended 1", _on, completedOn: _on.AddHours(4)),
            NewProcess("ended 2", _on, completedOn: _on.AddHours(5), failedOn: _on.AddHours(2)), // the date of the failure counts first
            NewProcess("ended 3", _on, failedOn: _on.AddHours(3)),
            NewProcess("ended 4", _on)]);

        var ascending = await List(new ProcessesFilter { NameContains = "ended " }, ProcessesOrderingProperty.EndedOn);

        ascending.Select(x => x.Name).Should().Equal("ended 4", "ended 2", "ended 3", "ended 1");
        ascending.Select(x => x.EndedOn).Should().Equal(null, _on.AddHours(2), _on.AddHours(3), _on.AddHours(4));
        (await List(new ProcessesFilter { NameContains = "ended " }, ProcessesOrderingProperty.EndedOn, ascending: false)).Select(x => x.Name).Should().Equal("ended 1", "ended 3", "ended 2", "ended 4");
    }

    [Fact]
    public async Task ListProcessesRequestSend_Name_CapitalsOnlyIgnoredBySearch()
    {
        await Add([NewProcess("Capitals of a process", _on)]);

        (await List(new ProcessesFilter { Name = "Capitals of a process" })).Should().ContainSingle();
        (await List(new ProcessesFilter { Name = "capitals of a process" })).Should().BeEmpty();
        (await List(new ProcessesFilter { NameContains = "CAPITALS OF" })).Should().ContainSingle();
    }

    // nothing deletes processes now, but one that is deleted in the database has to disappear
    [Fact]
    public async Task ProcessRequestsSend_DeletedProcess_NotReturned()
    {
        var process = NewProcess("deleted-process", _on);
        await Add([process]);
        (await Get(process.Id)).IsSuccess.Should().BeTrue();

        await Run<IApplicationDbContext, int>(x =>
        {
            x.Processes.Remove(x.Processes.WhereNotDeleted().Single(x => x.Id == process.Id)); // becomes a soft delete
            return x.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        (await Get(process.Id)).Error.Should().BeOfType<NotFoundError>();
        (await List(new ProcessesFilter { Id = [process.Id] })).Should().BeEmpty();
    }

    private static Process NewProcess(string name, DateTime? startedOn, DateTime? completedOn = null, DateTime? failedOn = null)
        => new() { Id = Guid.CreateVersion7(), CompletedOn = completedOn, FailedOn = failedOn, Name = name, StartedOn = startedOn };

    private Task Add(IEnumerable<Process> processes) => Run<IApplicationDbContext, int>(x =>
    {
        x.Processes.AddRange(processes);
        return x.SaveChangesAsync(TestContext.Current.CancellationToken);
    });

    private Task<Result<ProcessModel>> Get(Guid id) => Run<IMediator, Result<ProcessModel>>(x => x.Send(new GetProcessByIdRequest { Id = id }, TestContext.Current.CancellationToken));

    private async Task<IReadOnlyCollection<ProcessModel>> List(ProcessesFilter filter, ProcessesOrderingProperty property = default, bool ascending = true)
    {
        var request = new ListProcessesRequest { Filter = filter, OrderingMethod = new() { OrderBy = [new() { Ascending = ascending, Property = property }] } };
        return (await Run<IMediator, Result<ListProcessesResult>>(x => x.Send(request, TestContext.Current.CancellationToken))).Value.Items;
    }

    // each call gets its own scope, as in the Api
    private async Task<TResult> Run<TService, TResult>(Func<TService, Task<TResult>> action) where TService : notnull
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
