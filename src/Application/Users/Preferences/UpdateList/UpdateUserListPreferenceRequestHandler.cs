using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Domain.UserListPreferences;
using DispatchR.Abstractions.Send;
using EntityFramework.Exceptions.Common;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Preferences.UpdateList;

// only ever the caller's own; the last request counts, so there is no version
public sealed class UpdateUserListPreferenceRequestHandler(ILogger<UpdateUserListPreferenceRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<UpdateUserListPreferenceRequest, Task<Result<Success>>>
{
    private readonly ILogger<UpdateUserListPreferenceRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.UpdateUserListPreferences;

    public async Task<Result<Success>> Handle(UpdateUserListPreferenceRequest request, CancellationToken cancellationToken)
    {
        var userId = request.CurrentUser.Id;
        var preference = await _dbContext.UserListPreferences.AsTracking().SingleOrDefaultAsync(x => x.UserId == userId && x.List == request.List, cancellationToken);
        if (preference == null)
        {
            // several requests at the same moment can exceed it, by as many as there are
            var count = await _dbContext.UserListPreferences.CountAsync(x => x.UserId == userId, cancellationToken);
            if (count >= UserListPreference.MaxPerUser) return new ValidationError([new ValidationFailure(nameof(request.List), $"Preferences can be saved for at most {UserListPreference.MaxPerUser} lists")]);

            preference = new UserListPreference { Id = _dbContext.CreateSequentialGuid(), List = request.List, UserId = userId };
            _dbContext.UserListPreferences.Add(preference);
        }
        preference.PageSize = request.Model.PageSize;
        preference.AddedColumns = [.. request.Model.AddedColumns];
        preference.HiddenColumns = [.. request.Model.HiddenColumns];

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is DbUpdateConcurrencyException or UniqueConstraintException)
        {
            return PreferenceErrors.ChangedConcurrently();
        }

        _logger.LogDebug(LogEventId, "Preferences of user {UserId} for the list {List} updated", userId, request.List);

        return new Success();
    }
}
