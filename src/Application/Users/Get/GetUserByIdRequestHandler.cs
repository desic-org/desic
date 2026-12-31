using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Get;

public sealed class GetUserByIdRequestHandler(ILogger<GetUserByIdRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<GetUserByIdRequest, Task<Result<UserModel>>>
{
    private readonly ILogger<GetUserByIdRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.GetUser;

    public async Task<Result<UserModel>> Handle(GetUserByIdRequest request, CancellationToken cancellationToken)
    {
        var users = _dbContext.Users.WithDeleted(request.Deleted, request.CurrentUser, Permissions.Users.ReadDeleted, _logger, LogEventId, request.Id);
        if (users.IsFailure) return users.Error;

        // a user and their person are always deleted together
        var found = await users.Value.GetEntityByIdQuery(request.Id)
            .Select(x => new { User = x, DisplayName = _dbContext.People.IncludingDeletedUnchecked().Where(p => p.Id == x.PersonId).Select(p => p.DisplayName).FirstOrDefault() })
            .FirstOrDefaultAsync(cancellationToken);
        if (found == null)
        {
            _logger.LogDebug(LogEventId, "User with id {UserId} not found", request.Id);
            return UserErrors.NotFound(request.Id);
        }
        return found.User.ToModel(displayName: found.DisplayName);
    }
}
