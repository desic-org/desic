using Desic.Domain.Common.Entities;
using Microsoft.EntityFrameworkCore;

namespace Desic.Application.Common.Infrastructure;

public static class QueryFilters
{
    // the name of the global query filter that excludes the soft deleted rows of an entity from queries by default; every entity has its own, so that a query can ignore it for one table and keep it for the others
    public static string SoftDelete(Type entityType) => $"{nameof(SoftDelete)}:{entityType.Name}";

    // only for the table of this entity, another table in the query needs its own call; but a query that reads this table twice ignores it for both, even when only a subquery asks for it (add DeletedOn == null to the other one)
    // never use it in a query that decides access, unless that refuses deleted records itself (like the one for the current user)
    // to return deleted items use WithDeleted, which checks the permission, and this only for what was deleted together with an item that was found that way; a test has a list of every use
    public static IQueryable<T> IgnoreSoftDeleteFilter<T>(this IQueryable<T> source) where T : SoftDeletableEntity
        => source.IgnoreQueryFilters([SoftDelete(typeof(T))]);
}
