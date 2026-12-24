using Desic.Application.Users.Current;

namespace Desic.Application.Authorization;

internal static class PermissionGrants
{
    // nobody can give out a permission they don't have (otherwise being allowed to manage access would mean being allowed to do everything)
    internal static PermissionRequiredError? CheckCanGrant(this CurrentUser user, params IEnumerable<string> permissions)
        => user.CheckHasAll(permissions, rule: "Only users who have the same permissions can give them to others");

    // people choose a role by its name, so by exchanging the names of two roles someone could make others give out more than they think
    internal static PermissionRequiredError? CheckCanRenameRole(this CurrentUser user, IEnumerable<string> rolePermissions)
        => user.CheckHasAll(rolePermissions, rule: "Only users who have all permissions of a role can rename it");

    // having every permission is not enough, since administrators also get the ones added in the future
    internal static PermissionRequiredError? CheckCanChangeAdministrators(this CurrentUser user)
        => user.IsAdministrator ? null : new PermissionRequiredError("Only administrators can make someone an administrator or undo that");

    private static PermissionRequiredError? CheckHasAll(this CurrentUser user, IEnumerable<string> permissions, string rule)
    {
        var missing = permissions.Where(x => !user.HasPermission(x)).Order(StringComparer.Ordinal).ToList();
        return missing.Count == 0 ? null : new PermissionRequiredError($"{rule}, missing: {string.Join(", ", missing)}");
    }
}
