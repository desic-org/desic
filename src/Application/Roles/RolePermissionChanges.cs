using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Microsoft.EntityFrameworkCore;

namespace Desic.Application.Roles;

// adds and removes the permissions of a role, which must be tracked because each change also gives it a new version
// nothing is saved or checked here: every handler does its own checks first (see RoleErrors.CheckCanChange and PermissionGrants), because their order isn't the same everywhere
internal static class RolePermissionChanges
{
    private const int MaxAttempts = 10;

    // returns the ones that the role didn't have yet
    internal static async Task<List<string>> AddRolePermissionsAsync(this IApplicationDbContext dbContext, Role role, IReadOnlyCollection<string> permissions, CancellationToken cancellationToken)
    {
        if (permissions.Count == 0) return [];

        var existing = await dbContext.RolePermissions.WhereNotDeleted().Where(x => x.RoleId == role.Id && permissions.Contains(x.Permission)).Select(x => x.Permission).ToListAsync(cancellationToken);
        var added = permissions.Except(existing, StringComparer.Ordinal).ToList();
        dbContext.RolePermissions.AddRange(added.Select(x => new RolePermission { Id = dbContext.CreateSequentialGuid(), Permission = x, RoleId = role.Id }));
        if (added.Count > 0) SetNewVersion(role);
        return added;
    }

    // returns the ones that the role had
    internal static async Task<List<string>> RemoveRolePermissionsAsync(this IApplicationDbContext dbContext, Role role, IReadOnlyCollection<string> permissions, CancellationToken cancellationToken)
    {
        if (permissions.Count == 0) return [];

        var removed = await dbContext.RolePermissions.WhereNotDeleted().Where(x => x.RoleId == role.Id && permissions.Contains(x.Permission)).ToListAsync(cancellationToken);
        dbContext.RolePermissions.RemoveRange(removed); // soft deleted (see AuditingInterceptor in Infrastructure)
        if (removed.Count > 0) SetNewVersion(role);
        return [.. removed.Select(x => x.Permission)];
    }

    // for a change that doesn't depend on the version that the caller knows: when the role was changed at the same moment, it starts again with what is there now
    // of all requests that change a role at the same moment only one can be saved each time, so the last one needs as many attempts as there are requests
    internal static async Task<Result<Success>> TryAgainWhenRoleChangedAsync(this IApplicationDbContext dbContext, Func<Task<Result<Success>>> change)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                return await change();
            }
            catch (DbUpdateConcurrencyException)
            {
                dbContext.ClearChangeTracker(); // so that the next attempt reads the database, and doesn't save the records of this one
            }
        }
        return RoleErrors.ChangedConcurrently();
    }

    // makes the role part of the save, which only succeeds if its version is still the one that was read; AuditingInterceptor (Infrastructure) sets the value that is saved
    private static void SetNewVersion(Role role) => role.Version = Guid.NewGuid();
}
