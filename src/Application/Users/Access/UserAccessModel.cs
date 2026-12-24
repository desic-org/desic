namespace Desic.Application.Users.Access;

// what a user can do (while not disabled) and why
public class UserAccessModel
{
    public required IReadOnlyList<string> DirectPermissions { get; set; } // given to the user directly
    public required IReadOnlyList<string> Permissions { get; set; } // everything: from the roles and given directly
    public required IReadOnlyList<UserAccessRoleModel> Roles { get; set; }
    public required string Username { get; set; }
}

public class UserAccessRoleModel
{
    public required Guid Id { get; set; }
    public required string Name { get; set; }
    public required IReadOnlyList<string> Permissions { get; set; }
}
