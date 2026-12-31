using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Roles;
using Desic.Application.Users.Current;
using Desic.Domain.Roles;
using Desic.Domain.UserPermissions;
using Desic.Domain.UserRoles;
using Microsoft.EntityFrameworkCore;

namespace Desic.Application.Users.Access;

// the rules for changing the roles and direct permissions of a user (see also PermissionGrants, for giving permissions), and the changes themselves, without saving them
// these are separate functions because every handler has its own order, which decides the answer when more than one thing is wrong; the changes check nothing, so do that first
internal static class UserAccessChanges
{
    // nobody can give a role with a permission that they don't have, and only administrators can make someone an administrator
    internal static async Task<PermissionRequiredError?> CheckCanGiveRolesAsync(this IApplicationDbContext dbContext, CurrentUser currentUser, IReadOnlyCollection<Guid> roleIds, CancellationToken cancellationToken)
    {
        var others = roleIds.Where(x => x != SystemRoles.Administrator.Id).ToList();
        if (others.Count < roleIds.Count)
        {
            var cantChange = currentUser.CheckCanChangeAdministrators();
            if (cantChange != null) return cantChange;
        }
        if (others.Count == 0) return null;

        var permissions = await dbContext.GetRolePermissionsAsync(others, cancellationToken);
        return currentUser.CheckCanGrant(permissions.SelectMany(x => x).Distinct(StringComparer.Ordinal));
    }

    // the permissions of a role aren't needed to take it away, but only administrators can take away the role Administrator
    internal static PermissionRequiredError? CheckCanTakeRoles(this CurrentUser currentUser, IReadOnlyCollection<Guid> roleIds)
        => roleIds.Contains(SystemRoles.Administrator.Id) ? currentUser.CheckCanChangeAdministrators() : null;

    // only an error when the user has the role, because otherwise nothing changes
    internal static async Task<ConflictError?> CheckNotTakenFromLastAdministratorAsync(this IApplicationDbContext dbContext, Guid userId, IReadOnlyCollection<Guid> roleIds, CancellationToken cancellationToken)
    {
        if (!roleIds.Contains(SystemRoles.Administrator.Id)) return null;
        if (!await dbContext.UserRoles.WhereNotDeleted().AnyAsync(x => x.UserId == userId && x.RoleId == SystemRoles.Administrator.Id, cancellationToken)) return null;

        // two administrators removing each other at the same moment is not prevented, the first administrator setting of the DbUpdater can be used to recover
        if (await dbContext.QueryAdministratorUserIds().AnyAsync(x => x != userId, cancellationToken)) return null;
        return new ConflictError(ConflictReason.LastAdministrator, "The last administrator can't be removed");
    }

    // returns the ones that the user didn't have directly yet
    internal static async Task<List<string>> AddUserPermissionsAsync(this IApplicationDbContext dbContext, Guid userId, IReadOnlyCollection<string> permissions, CancellationToken cancellationToken)
    {
        if (permissions.Count == 0) return [];

        var existing = await dbContext.UserPermissions.WhereNotDeleted().Where(x => x.UserId == userId && permissions.Contains(x.Permission)).Select(x => x.Permission).ToListAsync(cancellationToken);
        var added = permissions.Except(existing, StringComparer.Ordinal).ToList();
        dbContext.UserPermissions.AddRange(added.Select(x => new UserPermission { Id = dbContext.CreateSequentialGuid(), Permission = x, UserId = userId }));
        return added;
    }

    // returns the ones that the user didn't have yet
    internal static async Task<List<Guid>> AddUserRolesAsync(this IApplicationDbContext dbContext, Guid userId, IReadOnlyCollection<Guid> roleIds, CancellationToken cancellationToken)
    {
        if (roleIds.Count == 0) return [];

        var existing = await dbContext.UserRoles.WhereNotDeleted().Where(x => x.UserId == userId && roleIds.Contains(x.RoleId)).Select(x => x.RoleId).ToListAsync(cancellationToken);
        var added = roleIds.Except(existing).ToList();
        dbContext.UserRoles.AddRange(added.Select(x => new UserRole { Id = dbContext.CreateSequentialGuid(), RoleId = x, UserId = userId }));
        return added;
    }

    // returns the ones that the user had directly
    internal static async Task<List<string>> RemoveUserPermissionsAsync(this IApplicationDbContext dbContext, Guid userId, IReadOnlyCollection<string> permissions, CancellationToken cancellationToken)
    {
        if (permissions.Count == 0) return [];

        var removed = await dbContext.UserPermissions.WhereNotDeleted().Where(x => x.UserId == userId && permissions.Contains(x.Permission)).ToListAsync(cancellationToken);
        dbContext.UserPermissions.RemoveRange(removed); // soft deleted (see AuditingInterceptor in Infrastructure)
        return [.. removed.Select(x => x.Permission)];
    }

    // returns the ones that the user had
    internal static async Task<List<Guid>> RemoveUserRolesAsync(this IApplicationDbContext dbContext, Guid userId, IReadOnlyCollection<Guid> roleIds, CancellationToken cancellationToken)
    {
        if (roleIds.Count == 0) return [];

        var removed = await dbContext.UserRoles.WhereNotDeleted().Where(x => x.UserId == userId && roleIds.Contains(x.RoleId)).ToListAsync(cancellationToken);
        dbContext.UserRoles.RemoveRange(removed); // soft deleted (see AuditingInterceptor in Infrastructure)
        return [.. removed.Select(x => x.RoleId)];
    }
}
