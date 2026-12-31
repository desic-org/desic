using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using DispatchR.Abstractions.Send;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Roles.ChangePermissions;

// allows exactly what the requests for a single permission allow, with the same rules (RoleErrors.CheckCanChange and PermissionGrants)
public sealed class ChangeRolePermissionsRequestHandler(ILogger<ChangeRolePermissionsRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<ChangeRolePermissionsRequest, Task<Result<Success>>>
{
    private readonly ILogger<ChangeRolePermissionsRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    public async Task<Result<Success>> Handle(ChangeRolePermissionsRequest request, CancellationToken cancellationToken)
    {
        // the request has already been validated by ChangeRolePermissionsRequestValidator (run by the ValidationBehavior mediator pipeline)

        // of these requests for the same role only one at a time: the save already allows only one of them, but SQL Server can end the others with an error (a deadlock); everything has to be read after this
        await using var transaction = await _dbContext.BeginExclusiveTransactionAsync<Role>(request.RoleId, cancellationToken);

        // the user of the request was loaded before its body was read, which can take minutes, so only use this one below
        var caller = await _dbContext.ReadAgainAsync(request.CurrentUser, [Permissions.Roles.Manage, Permissions.Roles.Read], cancellationToken);
        if (caller.IsFailure) return caller.Error;

        // tracked, because it gets a new version
        var role = await _dbContext.Roles.WhereNotDeleted().AsTracking().GetEntityByIdAsync(id: request.RoleId, cancellationToken: cancellationToken);
        if (role == null) return RoleErrors.NotFound(request.RoleId);

        var cantChange = role.CheckCanChange();
        if (cantChange != null) return cantChange;

        var cantGrant = caller.Value.CheckCanGrant(request.Model.AddPermissions);
        if (cantGrant != null) return cantGrant;

        if (role.Version != request.Version) return new VersionMismatchError();

        var added = await _dbContext.AddRolePermissionsAsync(role, request.Model.AddPermissions, cancellationToken);
        var removed = await _dbContext.RemoveRolePermissionsAsync(role, request.Model.RemovePermissions, cancellationToken);
        if (added.Count + removed.Count == 0) return new Success();

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken); // everything or nothing
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is DbUpdateConcurrencyException or UniqueConstraintException)
        {
            // a concurrent request changed or deleted the role, or a request for a single one added one of these permissions, after the role was loaded above
            return new VersionMismatchError();
        }

        foreach (var permission in added) _logger.LogInformation(LogEvents.AddRolePermission, "Permission {Permission} added to role {RoleId} by user {CurrentUserId}", permission, role.Id, caller.Value.Id);
        foreach (var permission in removed) _logger.LogInformation(LogEvents.RemoveRolePermission, "Permission {Permission} removed from role {RoleId} by user {CurrentUserId}", permission, role.Id, caller.Value.Id);

        return new Success();
    }
}
