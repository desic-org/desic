namespace Desic.Application.Roles.ChangePermissions;

// what to add and to remove, not the complete new list; everything is saved together or nothing is
public sealed record ChangeRolePermissions
{
    /// <summary>The keys of the permissions to add to the role, at most 100. Each key can only be in the list once. Use <c>GET /v1/permissions</c> to see all keys.</summary>
    /// <example>["users.read"]</example>
    public IReadOnlyList<string> AddPermissions { get; init; } = [];

    /// <summary>The keys of the permissions to remove from the role, at most 100. Each key can only be in the list once, and can't also be in <c>addPermissions</c>.</summary>
    /// <example>["countries.read"]</example>
    public IReadOnlyList<string> RemovePermissions { get; init; } = [];
}
