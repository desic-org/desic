using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users.Current;
using Desic.Domain.Roles;
using Microsoft.EntityFrameworkCore;

namespace Desic.Application.Authorization;

internal static class AdministratorRules
{
    // for changes to the user itself (their roles and permissions have their own rules, see PermissionGrants): only administrators can change an administrator
    // unlike QueryAdministratorUserIds this includes administrators who can't sign in at the moment
    internal static async Task<PermissionRequiredError?> CheckCanChangeUserAsync(this IApplicationDbContext dbContext, CurrentUser currentUser, Guid userId, CancellationToken cancellationToken)
    {
        if (currentUser.IsAdministrator) return null;
        var isAdministrator = await dbContext.UserRoles.WhereNotDeleted().AnyAsync(x => x.UserId == userId && x.RoleId == SystemRoles.Administrator.Id, cancellationToken);
        return isAdministrator ? new PermissionRequiredError("Only administrators can change an administrator") : null;
    }

    // for changes that prevent the user from signing in; two administrators doing this to each other at the same moment is not prevented (see UserAccessChanges)
    internal static async Task<ConflictError?> CheckNotLastAdministratorAsync(this IApplicationDbContext dbContext, Guid userId, CancellationToken cancellationToken)
    {
        var administratorIds = dbContext.QueryAdministratorUserIds();
        var isLast = await administratorIds.AnyAsync(x => x == userId, cancellationToken) && !await administratorIds.AnyAsync(x => x != userId, cancellationToken);
        return isLast ? new ConflictError(ConflictReason.LastAdministrator, "The last administrator can't be disabled or deleted") : null;
    }
}
