namespace Desic.Application.Users.Access;

/// <summary>What a user can do while they are not disabled, and why.</summary>
public class UserAccessModel
{
    /// <summary>The keys of the permissions that the user has directly, in alphabetical order. A role can also have the same permission.</summary>
    public required IReadOnlyList<string> DirectPermissions { get; set; } // given to the user directly
    /// <summary>The keys of all permissions of the user, from their roles and directly, in alphabetical order.</summary>
    public required IReadOnlyList<string> Permissions { get; set; } // everything: from the roles and given directly
    /// <summary>The roles of the user, in order of name.</summary>
    public required IReadOnlyList<UserAccessRoleModel> Roles { get; set; }
    public required string Username { get; set; }
}

/// <summary>A role of a user, with its permissions.</summary>
public class UserAccessRoleModel
{
    public required Guid Id { get; set; }
    public required string Name { get; set; }
    /// <summary>The keys of the permissions of this role, in alphabetical order.</summary>
    public required IReadOnlyList<string> Permissions { get; set; }
}
