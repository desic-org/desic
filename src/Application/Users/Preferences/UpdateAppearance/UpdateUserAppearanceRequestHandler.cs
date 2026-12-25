using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Domain.UserAppearances;
using DispatchR.Abstractions.Send;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Preferences.UpdateAppearance;

// only ever the caller's own; the last request counts, so there is no version
public sealed class UpdateUserAppearanceRequestHandler(ILogger<UpdateUserAppearanceRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<UpdateUserAppearanceRequest, Task<Result<Success>>>
{
    private readonly ILogger<UpdateUserAppearanceRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.UpdateUserAppearance;

    public async Task<Result<Success>> Handle(UpdateUserAppearanceRequest request, CancellationToken cancellationToken)
    {
        var userId = request.CurrentUser.Id;
        var appearance = await _dbContext.UserAppearances.AsTracking().SingleOrDefaultAsync(x => x.UserId == userId, cancellationToken);
        if (appearance == null)
        {
            appearance = new UserAppearance { Id = _dbContext.CreateSequentialGuid(), UserId = userId };
            _dbContext.UserAppearances.Add(appearance);
        }
        appearance.MainColor = request.Model.MainColor;
        appearance.Theme = request.Model.Theme;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is DbUpdateConcurrencyException or UniqueConstraintException)
        {
            return PreferenceErrors.ChangedConcurrently();
        }

        _logger.LogDebug(LogEventId, "Appearance of user {UserId} updated", userId);

        return new Success();
    }
}
