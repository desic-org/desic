using Desic.Application.Common;
using Desic.Domain.Roles;

namespace Desic.Application.Roles;

internal static class RoleErrors
{
    internal static NotFoundError NotFound(Guid id) => new($"Role with id '{id}' was not found");

    internal static ConflictError NameExists(string name) => new($"A role with name '{name}' already exists");

    // system roles are defined in code
    internal static ConflictError? CheckCanChange(this Role role)
        => SystemRoles.IsSystemRole(role.Id) ? new($"The role '{role.Name}' can't be changed or deleted") : null;
}
