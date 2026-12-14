using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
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
            from user in _dbContext.Users
            join person in _dbContext.People on user.PersonId equals person.Id
            where user.Id == id
            select new { User = user, person.DisplayName, person.Locale, person.TimeZone })
            .SingleOrDefaultAsync(cancellationToken);
        if (details == null)
        {
            _logger.LogDebug(LogEventId, "User with id {UserId} not found", id); // deleted since the request was authorized
            return UserErrors.NotFound(id);
        }

        return new CurrentUserModel(details.User.ToModel(displayName: details.DisplayName), request.CurrentUser.Permissions) { Locale = details.Locale, TimeZone = details.TimeZone };
    }
}
