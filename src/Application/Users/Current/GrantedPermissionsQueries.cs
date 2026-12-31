using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Microsoft.EntityFrameworkCore;

namespace Desic.Application.Users.Current;

internal static class GrantedPermissionsQueries
{
    // decides what a user can do, for every request
    // never use IncludingDeletedUnchecked here, and keep it apart from queries that do: soft deleted records must not grant anything
    internal static async Task<(IReadOnlySet<string> Permissions, bool IsAdministrator)> GetPermissionsAsync(this IApplicationDbContext dbContext, Guid userId, CancellationToken cancellationToken)
    {
        // Roles is joined to exclude soft deleted roles; the permissions of a role are left out in the join and not in the where, otherwise the administrator role, which has none, disappears
        var fromRoles =
            from userRole in dbContext.UserRoles.WhereNotDeleted()
            join role in dbContext.Roles.WhereNotDeleted() on userRole.RoleId equals role.Id
            join rolePermission in dbContext.RolePermissions.WhereNotDeleted() on role.Id equals rolePermission.RoleId into rolePermissions
            from rolePermission in rolePermissions.DefaultIfEmpty() // the administrator role has no permission records
            where userRole.UserId == userId
            select new { RoleId = (Guid?)role.Id, Permission = rolePermission == null ? null : rolePermission.Permission };
        var direct =
            from userPermission in dbContext.UserPermissions.WhereNotDeleted()
            where userPermission.UserId == userId
            select new { RoleId = (Guid?)null, Permission = (string?)userPermission.Permission };
        var granted = await fromRoles.Concat(direct).ToListAsync(cancellationToken);

        if (granted.Any(x => x.RoleId == SystemRoles.Administrator.Id)) return (Permissions.All, true);
        return (granted.Select(x => x.Permission).OfType<string>().Where(Permissions.All.Contains).ToHashSet(StringComparer.Ordinal), false); // ignores permissions that no longer exist
    }

    // the current user is loaded before the body of a request is read, and someone can send that slowly to keep what is taken away from them in the meantime
    // so a request that gives out access with a body first calls this, checks the permissions that its endpoint requires again, and then only uses the result
    internal static async Task<Result<CurrentUser>> ReadAgainAsync(this IApplicationDbContext dbContext, CurrentUser currentUser, IEnumerable<string> requiredPermissions, CancellationToken cancellationToken)
    {
        if (!await dbContext.Users.WhereNotDeleted().AnyAsync(x => x.Id == currentUser.Id && x.IsActive, cancellationToken)) return new UserNotActiveError();

        var (permissions, isAdministrator) = await dbContext.GetPermissionsAsync(currentUser.Id, cancellationToken);
        var result = currentUser with { Permissions = permissions, IsAdministrator = isAdministrator };
        var missing = requiredPermissions.FirstOrDefault(x => !result.HasPermission(x));
        return missing == null ? result : new PermissionRequiredError($"This requires the permission '{missing}'"); // the same text as before the request was read (RegisteredUserAuthorization in the Api)
    }
}
