using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;

namespace Desic.Application.EntityTypes;

internal sealed class EntityTypesOrderer<T> : BaseOrderer<EntityTypesOrderingProperty, T> where T : IReadOnlyEntityType, IReadOnlyGuidId
{
    public EntityTypesOrderer() : base(id: EntityTypesOrderingProperty.Id)
    {
        Map(EntityTypesOrderingProperty.Key, x => x.Key);
        Map(EntityTypesOrderingProperty.Name, x => x.Name);
    }
}
