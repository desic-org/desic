using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Disable;

public sealed class DisableUserRequestHandler(ILogger<DisableUserRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<DisableUserRequest, Task<Result<Success>>>
{
    private readonly ILogger<DisableUserRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.DisableUser;

    public async Task<Result<Success>> Handle(DisableUserRequest request, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users.WhereNotDeleted().AsTracking().GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (user == null) return UserErrors.NotFound(request.Id);

        var cantChange = await _dbContext.CheckCanChangeUserAsync(request.CurrentUser, user.Id, cancellationToken);
        if (cantChange != null) return cantChange;

        if (!user.IsActive) return new Success();

        var isLastAdministrator = await _dbContext.CheckNotLastAdministratorAsync(user.Id, cancellationToken);
        if (isLastAdministrator != null) return isLastAdministrator;

        // takes effect with the user's next request (see GetCurrentUserRequestHandler); their login, roles and permissions are kept for when they are enabled again
        user.IsActive = false;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return UserErrors.ChangedConcurrently();
        }

        _logger.LogInformation(LogEventId, "User {UserId} disabled by user {CurrentUserId}", user.Id, request.CurrentUser.Id);

        return new Success();
    }
}
