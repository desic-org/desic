using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Access.RemoveRole;

public sealed class RemoveUserRoleRequestHandler(ILogger<RemoveUserRoleRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<RemoveUserRoleRequest, Task<Result<Success>>>
{
    private readonly ILogger<RemoveUserRoleRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.RemoveUserRole;

    public async Task<Result<Success>> Handle(RemoveUserRoleRequest request, CancellationToken cancellationToken)
    {
        if (!await _dbContext.Users.WhereNotDeleted().AnyAsync(x => x.Id == request.UserId, cancellationToken)) return UserErrors.NotFound(request.UserId);

        var cantTake = request.CurrentUser.CheckCanTakeRoles([request.RoleId]);
        if (cantTake != null) return cantTake;

        var isLast = await _dbContext.CheckNotTakenFromLastAdministratorAsync(request.UserId, [request.RoleId], cancellationToken);
        if (isLast != null) return isLast;

        var removed = await _dbContext.RemoveUserRolesAsync(request.UserId, [request.RoleId], cancellationToken);
        if (removed.Count == 0) return new Success();

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(LogEventId, "Role {RoleId} taken away from user {UserId} by user {CurrentUserId}", request.RoleId, request.UserId, request.CurrentUser.Id);

        return new Success();
    }
}
