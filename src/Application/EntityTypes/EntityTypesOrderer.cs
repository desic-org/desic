using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;

namespace Desic.Application.EntityTypes;

internal sealed class EntityTypesOrderer<T> : EnumQueryableOrderer<EntityTypesOrderingProperty, T> where T : Domain.EntityTypes.IReadOnlyEntityType
{
    protected override IQueryableOrderer<T> Unique => By(x => x.Key); // the items don't have an id

    public EntityTypesOrderer()
    {
        Map(EntityTypesOrderingProperty.Key, x => x.Key);
        Map(EntityTypesOrderingProperty.Name, x => x.Name);
    }
}
