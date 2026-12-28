namespace Desic.Application.Authorization;

public class PermissionModel
{
    /// <summary>What the permission allows, in English.</summary>
    public required string Description { get; set; } // what it allows
    /// <summary>Identifies the permission, e.g. <c>users.read</c>. Use this value in other requests.</summary>
    public required string Key { get; set; } // the value of Permissions
}
