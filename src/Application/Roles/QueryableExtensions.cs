using Desic.Application.Common.Extensions;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Roles;

namespace Desic.Application.Roles;

public static class QueryableExtensions
{
    public static IQueryable<Role> ApplyFilter(this IQueryable<Role> source, RolesFilter filter)
    {
        var result = source.ApplyCommonFilters(filter);
        if (filter.Name != null) result = result.Where(x => x.Name == filter.Name);
        if (filter.NameContains != null) result = result.WhereContains(filter.NameContains, x => x.Name);
        return result;
    }

    // the filter is the one that was applied: the order by NameMatch needs its text
    public static IOrderedQueryable<Role> OrderBy(this IQueryable<Role> source, IOrderingMethod<RolesOrderingProperty> orderingMethod, RolesFilter filter)
        => new RolesOrderer(filter.NameContains).ApplyOrderingMethod(source, orderingMethod);

    public static IQueryable<RoleView> SelectToView(this IQueryable<Role> source)
        => source.Select(x => new RoleView(x) { Name = x.Name });
}
