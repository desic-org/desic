using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using DispatchR.Abstractions.Send;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Roles.Get;

public sealed class GetRoleByIdRequestHandler(ILogger<GetRoleByIdRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<GetRoleByIdRequest, Task<Result<RoleModel>>>
{
    private readonly ILogger<GetRoleByIdRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.GetRole;

    public async Task<Result<RoleModel>> Handle(GetRoleByIdRequest request, CancellationToken cancellationToken)
    {
        var roles = _dbContext.Roles.WithDeleted(request.Deleted, request.CurrentUser, Permissions.Roles.ReadDeleted, _logger, LogEventId, request.Id);
        if (roles.IsFailure) return roles.Error;

        var role = await roles.Value.GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (role == null)
        {
            _logger.LogDebug(LogEventId, "Role with id {RoleId} not found", request.Id);
            return RoleErrors.NotFound(request.Id);
        }

        // the records of its permissions stay when a role is deleted, so a deleted role shows the ones it had
        var permissions = await _dbContext.GetRolePermissionsAsync([role.Id], cancellationToken);
        return new RoleModel(role, permissions[role.Id]);
    }
}
