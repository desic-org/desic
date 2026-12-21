using Microsoft.EntityFrameworkCore;

namespace Desic.Application.Common.Infrastructure;

public static class QueryFilters
{
    // named global query filter applied to all soft deletable entities: excludes soft deleted rows from queries by default
    public const string SoftDelete = nameof(SoftDelete);

    // the filter is then ignored in the whole query, also for the other tables it reads, even when only a subquery asks for it: so never use it in a query that decides access, unless that refuses deleted records itself (like the one for the current user)
    // to return deleted items use WithDeleted, which checks the permission, and this only for what was deleted together with an item that was found that way; a test has a list of every use
    public static IQueryable<T> IgnoreSoftDeleteFilter<T>(this IQueryable<T> source) where T : class
        => source.IgnoreQueryFilters([SoftDelete]);
}
