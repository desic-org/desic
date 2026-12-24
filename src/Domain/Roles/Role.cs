using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;

namespace Desic.Domain.Roles;

// a named set of permissions (see RolePermission) that can be given to users (see UserRole)
// a soft deleted role must not grant anything, even if records linking it to users remain
public class Role : SoftDeletableEntity, IStaticEntityType, IReadOnlyNameable, IVersioned
{
    public static SystemEntityType ClassEntityType => SystemEntityTypes.Role;
    public override SystemEntityType SystemEntityType => ClassEntityType;

    public required string Name { get; set; }
    public Guid Version { get; set; } // of the name, not of its permissions, which are records of their own

    public const int MaxLengthName = 100;
}
