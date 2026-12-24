using Desic.Application.Common.Models;
using Desic.Domain.Roles;
using System.Diagnostics.CodeAnalysis;

namespace Desic.Application.Roles;

public class RoleModel : SoftDeletableModel
{
    public RoleModel() : base() { }

    [SetsRequiredMembers]
    public RoleModel(Role role, IEnumerable<string> permissions) : base(role)
    {
        IsSystem = SystemRoles.IsSystemRole(role.Id);
        Name = role.Name;
        Permissions = [.. permissions.Order(StringComparer.Ordinal)];
    }

    public required bool IsSystem { get; set; } // can't be changed or deleted (see SystemRoles)
    public required string Name { get; set; }
    public required IReadOnlyList<string> Permissions { get; set; }
}
