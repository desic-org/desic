namespace Desic.Application.Common.Infrastructure;

public static class QueryFilters
{
    // the name of the global query filter that excludes the soft deleted rows of an entity from queries; every entity has its own, so that a query can ignore it for one table and keep it for the others
    public static string SoftDelete(Type entityType) => $"{nameof(SoftDelete)}:{entityType.Name}";
}
