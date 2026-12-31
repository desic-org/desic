using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Access.RemovePermission;

public sealed class RemoveUserPermissionRequestHandler(ILogger<RemoveUserPermissionRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<RemoveUserPermissionRequest, Task<Result<Success>>>
{
    private readonly ILogger<RemoveUserPermissionRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.RemoveUserPermission;

    public async Task<Result<Success>> Handle(RemoveUserPermissionRequest request, CancellationToken cancellationToken)
    {
        if (!await _dbContext.Users.WhereNotDeleted().AnyAsync(x => x.Id == request.UserId, cancellationToken)) return UserErrors.NotFound(request.UserId);

        var removed = await _dbContext.RemoveUserPermissionsAsync(request.UserId, [request.Permission], cancellationToken);
        if (removed.Count == 0) return new Success();

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(LogEventId, "Permission {Permission} taken away from user {UserId} by user {CurrentUserId}", removed.Single(), request.UserId, request.CurrentUser.Id);

        return new Success();
    }
}
