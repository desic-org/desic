using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using Desic.Domain.UserPermissions;
using DispatchR.Abstractions.Send;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Access.AddPermission;

public sealed class AddUserPermissionRequestHandler(ILogger<AddUserPermissionRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<AddUserPermissionRequest, Task<Result<Success>>>
{
    private readonly ILogger<AddUserPermissionRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.AddUserPermission;

    public async Task<Result<Success>> Handle(AddUserPermissionRequest request, CancellationToken cancellationToken)
    {
        if (!Permissions.All.Contains(request.Permission)) return new NotFoundError(NotFoundItem.Permission, $"The permission '{request.Permission}' does not exist");

        var cantGrant = request.CurrentUser.CheckCanGrant(request.Permission);
        if (cantGrant != null) return cantGrant;

        if (!await _dbContext.Users.AnyAsync(x => x.Id == request.UserId, cancellationToken)) return UserErrors.NotFound(request.UserId);

        if (await _dbContext.UserPermissions.AnyAsync(x => x.UserId == request.UserId && x.Permission == request.Permission, cancellationToken)) return new Success();

        _dbContext.UserPermissions.Add(new UserPermission { Id = _dbContext.CreateSequentialGuid(), Permission = request.Permission, UserId = request.UserId });
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintException)
        {
            return new Success(); // added by a concurrent request after the check above
        }

        _logger.LogInformation(LogEventId, "Permission {Permission} given to user {UserId}", request.Permission, request.UserId);

        return new Success();
    }
}
