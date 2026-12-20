using Desic.Application.Common.Models;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;

namespace Desic.Application.Common.Extensions;

// applies the filters that lists share
// the compiler picks the method that fits both the filter and T: if T isn't known to be modifiable it silently picks the one for created, and the filters for modified do nothing
internal static class CommonFilterExtensions
{
    public static IQueryable<T> ApplyCommonFilters<T>(this IQueryable<T> source, BaseFilter filter) where T : IReadOnlyGuidId
        => filter.Id == null ? source : source.Where(x => filter.Id.Contains(x.Id));

    public static IQueryable<T> ApplyCommonFilters<T>(this IQueryable<T> source, CreatableFilter filter) where T : IReadOnlyCreatableEntity
    {
        var result = source.ApplyCommonFilters((BaseFilter)filter);
        if (filter.CreatedById != null) result = result.Where(x => filter.CreatedById.Contains(x.CreatedById));
        if (filter.CreatedByTypeKey != null)
        {
            var typeIds = GetTypeIds(filter.CreatedByTypeKey);
            result = result.Where(x => typeIds.Contains(x.CreatedByTypeId));
        }
        if (filter.CreatedOnMax != null) result = result.Where(x => x.CreatedOn <= filter.CreatedOnMax);
        if (filter.CreatedOnMin != null) result = result.Where(x => x.CreatedOn >= filter.CreatedOnMin);
        return result;
    }

    public static IQueryable<T> ApplyCommonFilters<T>(this IQueryable<T> source, ModifiableFilter filter) where T : IReadOnlyModifiableEntity
    {
        var result = source.ApplyCommonFilters((CreatableFilter)filter);
        if (filter.ModifiedById != null) result = result.Where(x => filter.ModifiedById.Contains(x.ModifiedById));
        if (filter.ModifiedByTypeKey != null)
        {
            var typeIds = GetTypeIds(filter.ModifiedByTypeKey);
            result = result.Where(x => typeIds.Contains(x.ModifiedByTypeId));
        }
        if (filter.ModifiedOnMax != null) result = result.Where(x => x.ModifiedOn <= filter.ModifiedOnMax);
        if (filter.ModifiedOnMin != null) result = result.Where(x => x.ModifiedOn >= filter.ModifiedOnMin);
        return result;
    }

    // the keys are known, see FilterRules
    private static List<Guid> GetTypeIds(IReadOnlyList<string> keys) => [.. keys.Select(x => SystemEntityTypes.GetByKey(x)!.Id)];
}
