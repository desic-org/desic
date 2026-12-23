using Desic.Application.Common.Interfaces;
using System.Linq.Expressions;

namespace Desic.Application.Common.Infrastructure;

// connects the values of an enum to what a list can be ordered by
internal abstract class EnumQueryableOrderer<TEnum, TSource> where TEnum : struct, Enum
{
    private readonly Dictionary<TEnum, IQueryableOrderer<TSource>> _mapping = [];

    // what is different for every item, usually the id (see BaseOrderer); always added as the last order: the database can return items with the same values in a different order for each query,
    // so without it items could be repeated or missing when going through the pages
    protected abstract IQueryableOrderer<TSource> Unique { get; }

    protected static IQueryableOrderer<TSource> By<TKey>(Expression<Func<TSource, TKey>> keySelector) => new QueryableOrderer<TSource, TKey> { KeySelector = keySelector };

    protected void Map<TKey>(TEnum property, Expression<Func<TSource, TKey>> keySelector)
    {
        _mapping.Add(property, By(keySelector));
    }

    public IOrderedQueryable<TSource> ApplyOrderingMethod(IQueryable<TSource> query, IOrderingMethod<TEnum> orderingMethod)
    {
        if (orderingMethod.OrderBy.Count == 0)
        {
            throw new ArgumentException($"{nameof(orderingMethod.OrderBy)} must contain at least one element", nameof(orderingMethod));
        }
        if (orderingMethod.OrderBy.Count > OrderingMethods.MaximumOrderByCount)
        {
            throw new ArgumentException($"{nameof(orderingMethod.OrderBy)} must contain at most {OrderingMethods.MaximumOrderByCount} elements", nameof(orderingMethod));
        }
        IOrderedQueryable<TSource> result = null!;
        bool first = true;
        foreach (var orderBy in orderingMethod.OrderBy)
        {
            if (!_mapping.TryGetValue(orderBy.Property, out var orderer))
            {
                throw new NotSupportedException($"Property has not been mapped: '{orderBy.Property}'");
            }
            if (first)
            {
                first = false;
                result = orderer.OrderBy(query: query, ascending: orderBy.Ascending);
            }
            else
            {
                result = orderer.ThenBy(query: result, ascending: orderBy.Ascending);
            }
        }
        // in the direction of the last order, otherwise SQL Server can't use the index of that order, in which items with the same value are in the order of their id (EF Core leaves out the id if it is already used)
        return Unique.ThenBy(query: result, ascending: orderingMethod.OrderBy[^1].Ascending);
    }
}
