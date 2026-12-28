using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Roles;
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
        if (!await _dbContext.Users.AnyAsync(x => x.Id == request.UserId, cancellationToken)) return UserErrors.NotFound(request.UserId);

        var isAdministratorRole = request.RoleId == SystemRoles.Administrator.Id;
        if (isAdministratorRole)
        {
            var cantChange = request.CurrentUser.CheckCanChangeAdministrators();
            if (cantChange != null) return cantChange;
        }

        var userRole = await _dbContext.UserRoles.SingleOrDefaultAsync(x => x.UserId == request.UserId && x.RoleId == request.RoleId, cancellationToken);
        if (userRole == null) return new Success();

        // two administrators removing each other at the same moment is not prevented, the first administrator setting of the DbUpdater can be used to recover
        if (isAdministratorRole && !await _dbContext.QueryAdministratorUserIds().AnyAsync(x => x != request.UserId, cancellationToken))
        {
            return new ConflictError(ConflictReason.LastAdministrator, "The last administrator can't be removed");
        }

        _dbContext.UserRoles.Remove(userRole); // soft deleted (see AuditingInterceptor in Infrastructure)
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(LogEventId, "Role {RoleId} taken away from user {UserId}", request.RoleId, request.UserId);

        return new Success();
    }
}
