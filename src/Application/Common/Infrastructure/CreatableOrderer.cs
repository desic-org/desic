using Desic.Domain.Common.Interfaces;

namespace Desic.Application.Common.Infrastructure;

internal abstract class CreatableOrderer<TEnum, TSource> : BaseOrderer<TEnum, TSource> where TEnum : struct, Enum where TSource : IReadOnlyCreatableEntity
{
    protected CreatableOrderer(TEnum id, TEnum createdOn) : base(id: id) => Map(createdOn, x => x.CreatedOn);
}
