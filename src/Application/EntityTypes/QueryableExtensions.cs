using Desic.Application.Common.Extensions;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;

namespace Desic.Application.EntityTypes;

public static class QueryableExtensions
{
    public static IQueryable<T> ApplyFilter<T>(this IQueryable<T> source, EntityTypesFilter filter) where T : IReadOnlyEntityType, IReadOnlyGuidId
    {
        var result = source.ApplyCommonFilters(filter);
        if (filter.Key != null)
        {
            result = result.Where(x => x.Key == filter.Key);
        }
        if (filter.Name != null)
        {
            result = result.Where(x => x.Name == filter.Name);
        }
        if (filter.NameContains != null)
        {
            result = result.WhereContains(filter.NameContains, x => x.Name);
        }
        return result;
    }

    public static IOrderedQueryable<T> OrderBy<T>(this IQueryable<T> source, IOrderingMethod<EntityTypesOrderingProperty> orderingMethod) where T : IReadOnlyEntityType, IReadOnlyGuidId
    {
        return new EntityTypesOrderer<T>().ApplyOrderingMethod(source, orderingMethod);
    }

    public static IQueryable<EntityTypeModel> SelectToModel<T>(this IQueryable<T> source) where T : IReadOnlyEntityType, IReadOnlyGuidId
        => source.Select(x => new EntityTypeModel { Id = x.Id, Key = x.Key, Name = x.Name });
}
