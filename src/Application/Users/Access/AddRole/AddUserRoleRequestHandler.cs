using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Roles;
using DispatchR.Abstractions.Send;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Access.AddRole;

public sealed class AddUserRoleRequestHandler(ILogger<AddUserRoleRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<AddUserRoleRequest, Task<Result<Success>>>
{
    private readonly ILogger<AddUserRoleRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.AddUserRole;

    public async Task<Result<Success>> Handle(AddUserRoleRequest request, CancellationToken cancellationToken)
    {
        if (!await _dbContext.Users.WhereNotDeleted().AnyAsync(x => x.Id == request.UserId, cancellationToken)) return UserErrors.NotFound(request.UserId);
        if (!await _dbContext.Roles.WhereNotDeleted().AnyAsync(x => x.Id == request.RoleId, cancellationToken)) return RoleErrors.NotFound(request.RoleId);

        var cantGive = await _dbContext.CheckCanGiveRolesAsync(request.CurrentUser, [request.RoleId], cancellationToken);
        if (cantGive != null) return cantGive;

        var added = await _dbContext.AddUserRolesAsync(request.UserId, [request.RoleId], cancellationToken);
        if (added.Count == 0) return new Success();

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintException)
        {
            return new Success(); // added by a concurrent request after the check above
        }

        _logger.LogInformation(LogEventId, "Role {RoleId} given to user {UserId} by user {CurrentUserId}", request.RoleId, request.UserId, request.CurrentUser.Id);

        return new Success();
    }
}
