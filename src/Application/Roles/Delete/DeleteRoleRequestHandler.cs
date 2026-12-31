using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Roles.Delete;

public sealed class DeleteRoleRequestHandler(ILogger<DeleteRoleRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<DeleteRoleRequest, Task<Result<Success>>>
{
    private readonly ILogger<DeleteRoleRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.DeleteRole;

    public async Task<Result<Success>> Handle(DeleteRoleRequest request, CancellationToken cancellationToken)
    {
        var role = await _dbContext.Roles.WhereNotDeleted().GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (role == null) return RoleErrors.NotFound(request.Id);

        var cantChange = role.CheckCanChange();
        if (cantChange != null) return cantChange;

        // deleted users don't count, since the role can't be taken away from them anymore
        var isUsed = await (
            from userRole in _dbContext.UserRoles.WhereNotDeleted()
            join user in _dbContext.Users.WhereNotDeleted() on userRole.UserId equals user.Id
            where userRole.RoleId == role.Id
            select user.Id).AnyAsync(cancellationToken);
        if (isUsed) return new ConflictError(ConflictReason.RoleInUse, $"The role '{role.Name}' can't be deleted because there are users who have it");

        _dbContext.Roles.Remove(role); // soft deleted (see AuditingInterceptor in Infrastructure)
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return RoleErrors.ChangedConcurrently(); // it or its permissions were changed, or it was deleted, after it was loaded above
        }
        // its permissions (and a user given the role by a concurrent request) remain linked to it, which is harmless because deleted roles don't grant anything

        _logger.LogInformation(LogEventId, "Role {RoleId} deleted by user {CurrentUserId}", role.Id, request.CurrentUser.Id);

        return new Success();
    }
}
