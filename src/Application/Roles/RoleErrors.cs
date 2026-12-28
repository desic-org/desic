using Desic.Application.Common;
using Desic.Domain.Roles;

namespace Desic.Application.Roles;

internal static class RoleErrors
{
    // for changes that don't depend on the version the caller knows (so not a VersionMismatchError) and can simply be repeated
    internal static ConflictError ChangedConcurrently() => new(ConflictReason.ChangedConcurrently, "The role was changed by someone else at the same moment, try again");

    internal static NotFoundError NotFound(Guid id) => new(NotFoundItem.Role, $"Role with id '{id}' was not found");

    internal static ConflictError NameExists(string name) => new(ConflictReason.RoleNameExists, $"A role with name '{name}' already exists");

    // system roles are defined in code
    internal static ConflictError? CheckCanChange(this Role role)
        => SystemRoles.IsSystemRole(role.Id) ? new(ConflictReason.SystemRole, $"The role '{role.Name}' can't be changed or deleted") : null;
}
