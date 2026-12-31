using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Microsoft.EntityFrameworkCore;

namespace Desic.Application.Roles;

internal static class RoleQueries
{
    // ignores permissions that no longer exist; roles without permissions are omitted
    // it doesn't check whether the roles are deleted, because a deleted role shows the permissions that it had; the callers have to find the roles first, with their own choice about deleted ones
    internal static async Task<ILookup<Guid, string>> GetRolePermissionsAsync(this IApplicationDbContext dbContext, IReadOnlyCollection<Guid> roleIds, CancellationToken cancellationToken)
    {
        var records = await dbContext.RolePermissions.WhereNotDeleted().Where(x => roleIds.Contains(x.RoleId)).Select(x => new { x.RoleId, x.Permission }).ToListAsync(cancellationToken);
        return records
            .Where(x => x.RoleId != SystemRoles.Administrator.Id && Permissions.All.Contains(x.Permission))
            .Concat(roleIds.Contains(SystemRoles.Administrator.Id) ? Permissions.All.Select(x => new { RoleId = SystemRoles.Administrator.Id, Permission = x }) : []) // has no permission records
            .ToLookup(x => x.RoleId, x => x.Permission);
    }
}
