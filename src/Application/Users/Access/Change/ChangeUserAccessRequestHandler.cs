using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Roles;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.Users;
using DispatchR.Abstractions.Send;
using EntityFramework.Exceptions.Common;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Access.Change;

// allows exactly what the requests for a single role or permission allow, with the same rules (UserAccessChanges and PermissionGrants)
public sealed class ChangeUserAccessRequestHandler(ILogger<ChangeUserAccessRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<ChangeUserAccessRequest, Task<Result<Success>>>
{
    private readonly ILogger<ChangeUserAccessRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    public async Task<Result<Success>> Handle(ChangeUserAccessRequest request, CancellationToken cancellationToken)
    {
        // the request has already been validated by ChangeUserAccessRequestValidator (run by the ValidationBehavior mediator pipeline)
        var (userId, model) = (request.UserId, request.Model);

        // of these requests for the same user only one at a time, so that another one at the same moment finds another version below; everything has to be read after this
        await using var transaction = await _dbContext.BeginExclusiveTransactionAsync<User>(userId, cancellationToken);

        // the user of the request was loaded before its body was read, which can take minutes, so only use this one below
        var caller = await _dbContext.ReadAgainAsync(request.CurrentUser, [Permissions.Users.ManageAccess, Permissions.Users.ReadAccess], cancellationToken);
        if (caller.IsFailure) return caller.Error;
        var currentUser = caller.Value;

        if (!await _dbContext.Users.WhereNotDeleted().AnyAsync(x => x.Id == userId, cancellationToken)) return UserErrors.NotFound(userId);

        var unknownRoles = await GetUnknownRolesAsync(model.AddRoleIds, cancellationToken);
        if (unknownRoles.Count > 0) return new ValidationError(unknownRoles);

        // before looking at what the user has, and also for what they already have or don't have: otherwise the answer would tell that to someone who may not see it
        var notAllowed = currentUser.CheckCanGrant(model.AddPermissions)
            ?? await _dbContext.CheckCanGiveRolesAsync(currentUser, model.AddRoleIds, cancellationToken)
            ?? currentUser.CheckCanTakeRoles(model.RemoveRoleIds);
        if (notAllowed != null) return notAllowed;

        // compared here and not by the save, so a request for a single role or permission at the very same moment can still be saved too
        var access = await _dbContext.GetUserAccessAsync(userId, cancellationToken);
        if (access == null) return UserErrors.NotFound(userId);
        if (access.Version != request.Version) return new VersionMismatchError();

        var isLast = await _dbContext.CheckNotTakenFromLastAdministratorAsync(userId, model.RemoveRoleIds, cancellationToken);
        if (isLast != null) return isLast;

        var addedRoles = await _dbContext.AddUserRolesAsync(userId, model.AddRoleIds, cancellationToken);
        var addedPermissions = await _dbContext.AddUserPermissionsAsync(userId, model.AddPermissions, cancellationToken);
        var removedRoles = await _dbContext.RemoveUserRolesAsync(userId, model.RemoveRoleIds, cancellationToken);
        var removedPermissions = await _dbContext.RemoveUserPermissionsAsync(userId, model.RemovePermissions, cancellationToken);

        if (addedRoles.Count + addedPermissions.Count + removedRoles.Count + removedPermissions.Count == 0) return new Success();

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken); // everything or nothing
            await transaction.CommitAsync(cancellationToken);
        }
        catch (UniqueConstraintException)
        {
            // a request for a single one gave it to the user after the check above, and nothing was saved, so unlike there this isn't a success
            return new VersionMismatchError();
        }

        foreach (var roleId in addedRoles) _logger.LogInformation(LogEvents.AddUserRole, "Role {RoleId} given to user {UserId} by user {CurrentUserId}", roleId, userId, currentUser.Id);
        foreach (var permission in addedPermissions) _logger.LogInformation(LogEvents.AddUserPermission, "Permission {Permission} given to user {UserId} by user {CurrentUserId}", permission, userId, currentUser.Id);
        foreach (var roleId in removedRoles) _logger.LogInformation(LogEvents.RemoveUserRole, "Role {RoleId} taken away from user {UserId} by user {CurrentUserId}", roleId, userId, currentUser.Id);
        foreach (var permission in removedPermissions) _logger.LogInformation(LogEvents.RemoveUserPermission, "Permission {Permission} taken away from user {UserId} by user {CurrentUserId}", permission, userId, currentUser.Id);

        return new Success();
    }

    // a deleted role gets the same text as one that never existed
    private async Task<List<ValidationFailure>> GetUnknownRolesAsync(IReadOnlyList<Guid> roleIds, CancellationToken cancellationToken)
    {
        if (roleIds.Count == 0) return [];

        var existing = await _dbContext.Roles.WhereNotDeleted().Where(x => roleIds.Contains(x.Id)).Select(x => x.Id).ToListAsync(cancellationToken);
        return [.. roleIds.Index().Where(x => !existing.Contains(x.Item)).Select(x => new ValidationFailure($"{nameof(ChangeUserAccess.AddRoleIds)}[{x.Index}]", RoleErrors.NotFound(x.Item).Message))];
    }
}
