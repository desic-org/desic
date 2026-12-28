namespace Desic.Application.Users.Access.Change;

// what to add and to remove, not the complete new lists; everything is saved together or nothing is
public sealed record ChangeUserAccess
{
    /// <summary>The ids of the roles to give to the user, at most 100. Each id can only be in the list once.</summary>
    /// <example>["a0000000-0000-0000-0000-000000000001"]</example>
    public IReadOnlyList<Guid> AddRoleIds { get; init; } = [];

    /// <summary>The ids of the roles to take away from the user, at most 100. Each id can only be in the list once, and can't also be in <c>addRoleIds</c>.</summary>
    /// <example>[]</example>
    public IReadOnlyList<Guid> RemoveRoleIds { get; init; } = [];

    /// <summary>The keys of the permissions to give to the user directly, at most 100. Each key can only be in the list once. Use <c>GET /v1/permissions</c> to see all keys.</summary>
    /// <example>["users.read"]</example>
    public IReadOnlyList<string> AddPermissions { get; init; } = [];

    /// <summary>The keys of the direct permissions to take away from the user, at most 100. Each key can only be in the list once, and can't also be in <c>addPermissions</c>.</summary>
    /// <example>["countries.read"]</example>
    public IReadOnlyList<string> RemovePermissions { get; init; } = [];
}
