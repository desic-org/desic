using Desic.Application.Common.Interfaces;
using Desic.Application.Roles;
using Desic.Domain.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Desic.Application.Users.Access;

internal static class UserAccessQueries
{
    // null: there is no such user, or it is deleted
    internal static async Task<UserAccessModel?> GetUserAccessAsync(this IApplicationDbContext dbContext, Guid userId, CancellationToken cancellationToken)
    {
        var username = await dbContext.Users.Where(x => x.Id == userId).Select(x => x.Username).FirstOrDefaultAsync(cancellationToken);
        if (username == null) return null;

        var roles = await (
            from userRole in dbContext.UserRoles
            join role in dbContext.Roles on userRole.RoleId equals role.Id
            where userRole.UserId == userId
            orderby role.Name
            select new { role.Id, role.Name }).ToListAsync(cancellationToken);
        var rolePermissions = await dbContext.GetRolePermissionsAsync([.. roles.Select(x => x.Id)], cancellationToken);
        var direct = await dbContext.UserPermissions.Where(x => x.UserId == userId).Select(x => x.Permission).ToListAsync(cancellationToken);
        direct.RemoveAll(x => !Permissions.All.Contains(x)); // ignores permissions that no longer exist

        return new UserAccessModel
        {
            DirectPermissions = Sort(direct),
            Permissions = Sort(rolePermissions.SelectMany(x => x).Union(direct)),
            Roles = [.. roles.Select(x => new UserAccessRoleModel { Id = x.Id, Name = x.Name, Permissions = Sort(rolePermissions[x.Id]) })],
            Username = username,
        };
    }

    private static List<string> Sort(IEnumerable<string> permissions) => [.. permissions.Order(StringComparer.Ordinal)];
}
