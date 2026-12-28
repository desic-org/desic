namespace Desic.Application.Roles.Create;

public sealed record CreateRole
{
    /// <summary>The name can't start or end with a space, and can't contain line breaks and most invisible characters.</summary>
    /// <example>Support</example>
    public required string Name { get; init; }

    /// <summary>The keys of the permissions of the new role, at most 100. Each key can only be in the list once. Use <c>GET /v1/permissions</c> to see all keys.</summary>
    /// <example>["users.read"]</example>
    public IReadOnlyList<string> Permissions { get; init; } = [];
}
