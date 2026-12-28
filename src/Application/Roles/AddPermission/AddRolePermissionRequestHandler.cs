using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using Desic.Domain.RolePermissions;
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

        var role = await _dbContext.Roles.GetEntityByIdAsync(id: request.RoleId, cancellationToken: cancellationToken);
        if (role == null) return RoleErrors.NotFound(request.RoleId);

        var cantChange = role.CheckCanChange();
        if (cantChange != null) return cantChange;

        if (await _dbContext.RolePermissions.AnyAsync(x => x.RoleId == role.Id && x.Permission == request.Permission, cancellationToken)) return new Success();

        _dbContext.RolePermissions.Add(new RolePermission { Id = _dbContext.CreateSequentialGuid(), Permission = request.Permission, RoleId = role.Id });
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintException)
        {
            return new Success(); // added by a concurrent request after the check above
        }

        _logger.LogInformation(LogEventId, "Permission {Permission} added to role {RoleId}", request.Permission, role.Id);

        return new Success();
    }
}
