using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Microsoft.EntityFrameworkCore;

namespace Desic.Application.Users.Current;

internal static class GrantedPermissionsQueries
{
    // decides what a user can do, for every request
    // never use IgnoreSoftDeleteFilter here, and keep it apart from queries that do: soft deleted records must not grant anything
    internal static async Task<(IReadOnlySet<string> Permissions, bool IsAdministrator)> GetPermissionsAsync(this IApplicationDbContext dbContext, Guid userId, CancellationToken cancellationToken)
    {
        // Roles is joined to exclude soft deleted roles
        var fromRoles =
            from userRole in dbContext.UserRoles
            join role in dbContext.Roles on userRole.RoleId equals role.Id
            join rolePermission in dbContext.RolePermissions on role.Id equals rolePermission.RoleId into rolePermissions
            from rolePermission in rolePermissions.DefaultIfEmpty() // the administrator role has no permission records
            where userRole.UserId == userId
            select new { RoleId = (Guid?)role.Id, Permission = rolePermission == null ? null : rolePermission.Permission };
        var direct =
            from userPermission in dbContext.UserPermissions
            where userPermission.UserId == userId
            select new { RoleId = (Guid?)null, Permission = (string?)userPermission.Permission };
        var granted = await fromRoles.Concat(direct).ToListAsync(cancellationToken);

        if (granted.Any(x => x.RoleId == SystemRoles.Administrator.Id)) return (Permissions.All, true);
        return (granted.Select(x => x.Permission).OfType<string>().Where(Permissions.All.Contains).ToHashSet(StringComparer.Ordinal), false); // ignores permissions that no longer exist
    }
}
