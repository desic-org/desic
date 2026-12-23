using Desic.Application.Common.Interfaces;
using Desic.Domain.Common.Interfaces;

namespace Desic.Application.Common.Infrastructure;

// for a list whose items have an id
internal abstract class BaseOrderer<TEnum, TSource> : EnumQueryableOrderer<TEnum, TSource> where TEnum : struct, Enum where TSource : IReadOnlyGuidId
{
    protected sealed override IQueryableOrderer<TSource> Unique => By(x => x.Id);
}
