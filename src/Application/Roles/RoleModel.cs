using Desic.Application.Common.Models;
using Desic.Domain.Roles;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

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
        Version = role.Version;
    }

    public required bool IsSystem { get; set; } // can't be changed or deleted (see SystemRoles)
    public required string Name { get; set; }
    public required IReadOnlyList<string> Permissions { get; set; }
    [JsonIgnore] // returned by the Api in the ETag header instead
    public Guid Version { get; set; } // doesn't cover the permissions
}
