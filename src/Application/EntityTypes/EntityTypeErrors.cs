using Desic.Application.Common;

namespace Desic.Application.EntityTypes;

internal static class EntityTypeErrors
{
    internal static NotFoundError NotFound(Guid id) => new(NotFoundItem.EntityType, $"Entity type with id '{id}' was not found");
}
