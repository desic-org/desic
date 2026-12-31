using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users.Preferences;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Current;

public sealed class GetCurrentUserDetailsRequestHandler(ILogger<GetCurrentUserDetailsRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<GetCurrentUserDetailsRequest, Task<Result<CurrentUserModel>>>
{
    private readonly ILogger<GetCurrentUserDetailsRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.GetCurrentUserDetails;

    public async Task<Result<CurrentUserModel>> Handle(GetCurrentUserDetailsRequest request, CancellationToken cancellationToken)
    {
        var id = request.CurrentUser.Id;
        var details = await (
            from user in _dbContext.Users.WhereNotDeleted()
            join person in _dbContext.People.WhereNotDeleted() on user.PersonId equals person.Id
            join appearance in _dbContext.UserAppearances on user.Id equals appearance.UserId into appearances
            from appearance in appearances.DefaultIfEmpty()
            where user.Id == id
            select new { User = user, Appearance = appearance, person.DisplayName, person.Locale, person.TimeZone })
            .SingleOrDefaultAsync(cancellationToken);
        if (details == null)
        {
            _logger.LogDebug(LogEventId, "User with id {UserId} not found", id); // deleted since the request was authorized
            return UserErrors.NotFound(id);
        }

        var lists = await _dbContext.UserListPreferences.Where(x => x.UserId == id).OrderBy(x => x.List).ToListAsync(cancellationToken);
        var preferences = new UserPreferencesModel
        {
            Appearance = details.Appearance == null ? null : new UserAppearanceModel { MainColor = details.Appearance.MainColor, Theme = details.Appearance.Theme },
            Lists = [.. lists.Select(UserListPreferenceModel.From)],
        };

        return new CurrentUserModel(details.User.ToModel(displayName: details.DisplayName), request.CurrentUser.Permissions, preferences) { Locale = details.Locale, TimeZone = details.TimeZone };
    }
}
