using Desic.Application.Common.Extensions;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Roles;

namespace Desic.Application.Roles;

public static class QueryableExtensions
{
    public static IQueryable<Role> ApplyFilter(this IQueryable<Role> source, RolesFilter filter)
    {
        var result = source;
        if (filter.Id != null) result = result.Where(x => x.Id == filter.Id);
        if (filter.Name != null) result = result.Where(x => x.Name == filter.Name);
        if (filter.NameContains != null) result = result.WhereContains(filter.NameContains, x => x.Name);
        return result;
    }

    public static IOrderedQueryable<Role> OrderBy(this IQueryable<Role> source, IOrderingMethod<RolesOrderingProperty> orderingMethod)
        => new RolesOrderer().ApplyOrderingMethod(source, orderingMethod);

    public static IQueryable<RoleView> SelectToView(this IQueryable<Role> source)
        => source.Select(x => new RoleView { Id = x.Id, Name = x.Name });
}
