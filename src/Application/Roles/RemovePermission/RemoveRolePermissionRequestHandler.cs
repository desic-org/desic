using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Roles.RemovePermission;

public sealed class RemoveRolePermissionRequestHandler(ILogger<RemoveRolePermissionRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<RemoveRolePermissionRequest, Task<Result<Success>>>
{
    private readonly ILogger<RemoveRolePermissionRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.RemoveRolePermission;

    public Task<Result<Success>> Handle(RemoveRolePermissionRequest request, CancellationToken cancellationToken)
        => _dbContext.TryAgainWhenRoleChangedAsync(() => RemoveAsync(request, cancellationToken));

    private async Task<Result<Success>> RemoveAsync(RemoveRolePermissionRequest request, CancellationToken cancellationToken)
    {
        // tracked, because it gets a new version
        var role = await _dbContext.Roles.WhereNotDeleted().AsTracking().GetEntityByIdAsync(id: request.RoleId, cancellationToken: cancellationToken);
        if (role == null) return RoleErrors.NotFound(request.RoleId);

        var cantChange = role.CheckCanChange();
        if (cantChange != null) return cantChange;

        var removed = await _dbContext.RemoveRolePermissionsAsync(role, [request.Permission], cancellationToken);
        if (removed.Count == 0) return new Success();

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(LogEventId, "Permission {Permission} removed from role {RoleId} by user {CurrentUserId}", removed.Single(), role.Id, request.CurrentUser.Id);

        return new Success();
    }
}
