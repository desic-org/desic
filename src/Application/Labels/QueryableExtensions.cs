using Desic.Application.Common.Extensions;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Labels;

namespace Desic.Application.Labels;

public static class QueryableExtensions
{
    public static IQueryable<Label> ApplyFilter(this IQueryable<Label> source, LabelsFilter filter)
    {
        var result = source.ApplyCommonFilters(filter);
        if (filter.Name != null) result = result.Where(x => x.Name == filter.Name);
        if (filter.NameContains != null) result = result.WhereContains(filter.NameContains, x => x.Name);
        return result;
    }

    public static IOrderedQueryable<Label> OrderBy(this IQueryable<Label> source, IOrderingMethod<LabelsOrderingProperty> orderingMethod)
        => new LabelsOrderer().ApplyOrderingMethod(source, orderingMethod);

    public static IQueryable<LabelModel> SelectToModel(this IQueryable<Label> source) => source.Select(x => new LabelModel(x));
}
