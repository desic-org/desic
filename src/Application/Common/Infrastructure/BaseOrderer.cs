using Desic.Application.Common.Interfaces;
using Desic.Domain.Common.Interfaces;

namespace Desic.Application.Common.Infrastructure;

// connect the orders that lists share, one class per base class of the entities; a list passes the values of its own enum, so forgetting one doesn't compile
internal abstract class BaseOrderer<TEnum, TSource> : EnumQueryableOrderer<TEnum, TSource> where TEnum : struct, Enum where TSource : IReadOnlyGuidId
{
    protected BaseOrderer(TEnum id) => Map(id, x => x.Id);

    protected sealed override IQueryableOrderer<TSource> Unique => By(x => x.Id);
}
