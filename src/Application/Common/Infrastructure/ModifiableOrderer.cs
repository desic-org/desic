using Desic.Domain.Common.Interfaces;

namespace Desic.Application.Common.Infrastructure;

internal abstract class ModifiableOrderer<TEnum, TSource> : CreatableOrderer<TEnum, TSource> where TEnum : struct, Enum where TSource : IReadOnlyModifiableEntity
{
    protected ModifiableOrderer(TEnum id, TEnum createdOn, TEnum modifiedOn) : base(id: id, createdOn: createdOn) => Map(modifiedOn, x => x.ModifiedOn);
}
