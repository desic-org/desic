using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Preferences.Reset;

public sealed class ResetUserPreferencesRequestHandler(ILogger<ResetUserPreferencesRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<ResetUserPreferencesRequest, Task<Result<Success>>>
{
    private readonly ILogger<ResetUserPreferencesRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.ResetUserPreferences;

    public async Task<Result<Success>> Handle(ResetUserPreferencesRequest request, CancellationToken cancellationToken)
    {
        // really deleted, not soft deleted: nobody needs the history of these; not with ExecuteDelete, so that everything that checks what is saved also sees this
        var userId = request.CurrentUser.Id;
        _dbContext.UserAppearances.RemoveRange(await _dbContext.UserAppearances.Where(x => x.UserId == userId).ToListAsync(cancellationToken));
        _dbContext.UserListPreferences.RemoveRange(await _dbContext.UserListPreferences.Where(x => x.UserId == userId).ToListAsync(cancellationToken));

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return PreferenceErrors.ChangedConcurrently();
        }

        _logger.LogDebug(LogEventId, "Preferences of user {UserId} reset", userId);

        return new Success();
    }
}
