namespace Desic.Application.Authorization;

public class PermissionModel
{
    public required string Description { get; set; } // what it allows
    public required string Key { get; set; } // the value of Permissions
}
