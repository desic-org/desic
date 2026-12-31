using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Enable;

public sealed class EnableUserRequestHandler(ILogger<EnableUserRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<EnableUserRequest, Task<Result<Success>>>
{
    private readonly ILogger<EnableUserRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.EnableUser;

    public async Task<Result<Success>> Handle(EnableUserRequest request, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users.WhereNotDeleted().AsTracking().GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (user == null) return UserErrors.NotFound(request.Id);

        var cantChange = await _dbContext.CheckCanChangeUserAsync(request.CurrentUser, user.Id, cancellationToken);
        if (cantChange != null) return cantChange;

        if (user.IsActive) return new Success();

        user.IsActive = true; // with the same roles and permissions as before

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return UserErrors.ChangedConcurrently();
        }

        _logger.LogInformation(LogEventId, "User {UserId} enabled by user {CurrentUserId}", user.Id, request.CurrentUser.Id);

        return new Success();
    }
}
