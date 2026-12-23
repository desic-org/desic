using Desic.Domain.Common.Interfaces;

namespace Desic.Application.Common.Infrastructure;

internal abstract class SoftDeletableOrderer<TEnum, TSource> : ModifiableOrderer<TEnum, TSource> where TEnum : struct, Enum where TSource : IReadOnlySoftDeletableEntity
{
    protected SoftDeletableOrderer(TEnum id, TEnum createdOn, TEnum modifiedOn, TEnum deletedOn) : base(id: id, createdOn: createdOn, modifiedOn: modifiedOn) => Map(deletedOn, x => x.DeletedOn);
}
