using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.People;
using Desic.Domain.Users;
using DispatchR.Abstractions.Send;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Create;

public sealed class CreateUserRequestHandler(ILogger<CreateUserRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<CreateUserRequest, Task<Result<CreateUserResult>>>
{
    private readonly ILogger<CreateUserRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.CreateUser;

    public async Task<Result<CreateUserResult>> Handle(CreateUserRequest request, CancellationToken cancellationToken)
    {
        // the request has already been validated by CreateUserRequestValidator (run by the ValidationBehavior mediator pipeline)

        // soft deleted users are included because usernames remain reserved after deletion (and are covered by the unique index)
        if (await _dbContext.Users.IncludingDeletedUnchecked().AnyAsync(x => x.Username == request.Model.Username, cancellationToken))
        {
            return UsernameConflict(request.Model.Username);
        }

        var userId = _dbContext.CreateSequentialGuid();
        var person = new Person { Id = _dbContext.CreateSequentialGuid() };
        var user = new User
        {
            Id = userId,
            IsActive = true,
            Username = request.Model.Username,
            PersonId = person.Id,
        };
        // the created/modified audit values are filled in when the changes are saved (see AuditingInterceptor in Infrastructure)

        _dbContext.People.Add(person);
        _dbContext.Users.Add(user);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintException ex) when (ex.IsUsernameViolation())
        {
            // a concurrent request created a user with the same username after the check above
            return UsernameConflict(request.Model.Username);
        }

        _logger.LogDebug(LogEventId, "User was successfully persisted with id = {UserId}", user.Id);

        var result = new CreateUserResult { Id = user.Id, Version = user.Version };

        if (!request.ReturnRepresentation) return result;

        result.Model = user.ToModel(displayName: null);

        return result;
    }

    private ConflictError UsernameConflict(string username)
    {
        _logger.LogDebug(LogEventId, "A user with username '{Username}' already exists", username);
        return UserErrors.UsernameExists(username);
    }
}
