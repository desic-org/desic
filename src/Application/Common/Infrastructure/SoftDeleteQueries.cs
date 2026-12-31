using Desic.Domain.Common.Entities;
using Microsoft.EntityFrameworkCore;

namespace Desic.Application.Common.Infrastructure;

// every query says for each table with soft delete that it names what to do with deleted records, directly after the table: with one of these methods, or with WithDeleted (Authorization/DeletedItemsQueries.cs) for items to return; a query without a choice is refused (SoftDeleteChoiceInterceptor in Infrastructure)
public static class SoftDeleteQueries
{
    // no filter has this name: it only marks the query, so that SoftDeleteChoiceInterceptor (Infrastructure) sees that this was a choice
    public const string IncludingDeletedMark = "IncludingDeleted";

    // for nearly every query; in a left join it belongs on the joined table, because in the where at the end it also leaves out the records without a match
    public static IQueryable<T> WhereNotDeleted<T>(this IQueryable<T> source) where T : SoftDeletableEntity => source.Where(x => x.DeletedOn == null);

    // never use it in a query that decides access, unless that refuses deleted records itself (like the one for the current user)
    // to return deleted items use WithDeleted, which checks the permission, and this only for what was deleted together with an item that was found that way; a test has a list of every use (DeletedItemsQueriesTests)
    public static IQueryable<T> IncludingDeletedUnchecked<T>(this IQueryable<T> source) where T : SoftDeletableEntity => source.IgnoreQueryFilters([QueryFilters.SoftDelete(typeof(T)), IncludingDeletedMark]);
}
