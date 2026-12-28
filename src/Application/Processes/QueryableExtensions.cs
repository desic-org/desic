using Desic.Application.Common.Extensions;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Processes;
using System.Linq.Expressions;

namespace Desic.Application.Processes;

public static class QueryableExtensions
{
    public static IQueryable<Process> ApplyFilter(this IQueryable<Process> source, ProcessesFilter filter)
    {
        var result = source.ApplyCommonFilters(filter);
        if (filter.Name != null) result = result.Where(x => x.Name == filter.Name);
        if (filter.NameContains != null) result = result.WhereContains(filter.NameContains, x => x.Name);
        if (filter.StartedOnMax != null) result = result.Where(x => x.StartedOn <= filter.StartedOnMax);
        if (filter.StartedOnMin != null) result = result.Where(x => x.StartedOn >= filter.StartedOnMin);
        if (filter.Status != null) result = result.Where(HasStatus(filter.Status.Value));
        return result;
    }

    public static IOrderedQueryable<Process> OrderBy(this IQueryable<Process> source, IOrderingMethod<ProcessesOrderingProperty> orderingMethod)
        => new ProcessesOrderer().ApplyOrderingMethod(source, orderingMethod);

    public static IQueryable<ProcessModel> SelectToModel(this IQueryable<Process> source) => source.Select(x => new ProcessModel(x));

    // the same rules as Process.Status, which the database doesn't know; a test compares both for every combination of the dates
    private static Expression<Func<Process, bool>> HasStatus(ProcessStatus status) => status switch
    {
        ProcessStatus.NotStarted => x => x.StartedOn == null,
        ProcessStatus.Started => x => x.StartedOn != null && x.FailedOn == null && x.CompletedOn == null,
        ProcessStatus.Failed => x => x.StartedOn != null && x.FailedOn != null,
        ProcessStatus.Completed => x => x.StartedOn != null && x.FailedOn == null && x.CompletedOn != null,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "This status has no filter"),
    };
}
