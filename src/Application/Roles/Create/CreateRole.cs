namespace Desic.Application.Roles.Create;

// permissions are added afterwards, one at a time (see AddRolePermissionRequest)
public sealed record CreateRole
{
    /// <summary>The name can't start or end with a space, and can't contain line breaks and most invisible characters.</summary>
    /// <example>Support</example>
    public required string Name { get; init; }
}
