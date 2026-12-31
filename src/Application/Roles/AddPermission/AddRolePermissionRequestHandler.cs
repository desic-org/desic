using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using DispatchR.Abstractions.Send;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Roles.AddPermission;

public sealed class AddRolePermissionRequestHandler(ILogger<AddRolePermissionRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<AddRolePermissionRequest, Task<Result<Success>>>
{
    private readonly ILogger<AddRolePermissionRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.AddRolePermission;

    public async Task<Result<Success>> Handle(AddRolePermissionRequest request, CancellationToken cancellationToken)
    {
        if (!Permissions.All.Contains(request.Permission)) return new NotFoundError(NotFoundItem.Permission, $"The permission '{request.Permission}' does not exist");

        var cantGrant = request.CurrentUser.CheckCanGrant(request.Permission);
        if (cantGrant != null) return cantGrant;

        return await _dbContext.TryAgainWhenRoleChangedAsync(() => AddAsync(request, cancellationToken));
    }

    private async Task<Result<Success>> AddAsync(AddRolePermissionRequest request, CancellationToken cancellationToken)
    {
        // tracked, because it gets a new version
        var role = await _dbContext.Roles.WhereNotDeleted().AsTracking().GetEntityByIdAsync(id: request.RoleId, cancellationToken: cancellationToken);
        if (role == null) return RoleErrors.NotFound(request.RoleId);

        var cantChange = role.CheckCanChange();
        if (cantChange != null) return cantChange;

        var added = await _dbContext.AddRolePermissionsAsync(role, [request.Permission], cancellationToken);
        if (added.Count == 0) return new Success();

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintException)
        {
            return new Success(); // added by a concurrent request after the check above
        }

        _logger.LogInformation(LogEventId, "Permission {Permission} added to role {RoleId} by user {CurrentUserId}", request.Permission, role.Id, request.CurrentUser.Id);

        return new Success();
    }
}
