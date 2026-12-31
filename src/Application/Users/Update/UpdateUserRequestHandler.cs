using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Update;

public sealed class UpdateUserRequestHandler(ILogger<UpdateUserRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<UpdateUserRequest, Task<Result<UserModel>>>
{
    private readonly ILogger<UpdateUserRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.UpdateUser;

    public async Task<Result<UserModel>> Handle(UpdateUserRequest request, CancellationToken cancellationToken)
    {
        // tracked, so that only the values that actually change are saved (queries don't track by default)
        var user = await _dbContext.Users.WhereNotDeleted().AsTracking().GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (user == null) return UserErrors.NotFound(request.Id);

        var cantChange = await _dbContext.CheckCanChangeUserAsync(request.CurrentUser, user.Id, cancellationToken);
        if (cantChange != null) return cantChange;

        if (user.Version != request.Version) return new VersionMismatchError();

        // soft deleted users are included because usernames remain reserved after deletion (and are covered by the unique index)
        var username = request.Model.Username;
        if (await _dbContext.Users.IncludingDeletedUnchecked().AnyAsync(x => x.Username == username && x.Id != user.Id, cancellationToken)) return UserErrors.UsernameExists(username);

        user.Username = username;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken); // also sets the modified audit values and the new version (see AuditingInterceptor in Infrastructure)
        }
        catch (DbUpdateConcurrencyException)
        {
            // a concurrent request changed or deleted the user after it was loaded above
            return new VersionMismatchError();
        }
        catch (UniqueConstraintException ex) when (ex.IsUsernameViolation())
        {
            // a concurrent request took the username after the check above
            return UserErrors.UsernameExists(username);
        }

        _logger.LogInformation(LogEventId, "User {UserId} updated by user {CurrentUserId}", user.Id, request.CurrentUser.Id);

        var displayName = await _dbContext.People.WhereNotDeleted().Where(x => x.Id == user.PersonId).Select(x => x.DisplayName).FirstOrDefaultAsync(cancellationToken);
        return user.ToModel(displayName: displayName);
    }
}
