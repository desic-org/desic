using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Interfaces;
using Desic.Application.People;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Delete;

public sealed class DeleteUserRequestHandler(ILogger<DeleteUserRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<DeleteUserRequest, Task<Result<Success>>>
{
    private readonly ILogger<DeleteUserRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.DeleteUser;

    public async Task<Result<Success>> Handle(DeleteUserRequest request, CancellationToken cancellationToken)
    {
        var user = await _dbContext.Users.GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (user == null) return UserErrors.NotFound(request.Id);

        var cantChange = await _dbContext.CheckCanChangeUserAsync(request.CurrentUser, user.Id, cancellationToken);
        if (cantChange != null) return cantChange;

        var isLastAdministrator = await _dbContext.CheckNotLastAdministratorAsync(user.Id, cancellationToken);
        if (isLastAdministrator != null) return isLastAdministrator;

        // soft deleted (see AuditingInterceptor in Infrastructure), which takes effect with the user's next request (see GetCurrentUserRequestHandler)
        // their login remains linked, so they can't regain access by registering again; their roles and permissions also remain, which is harmless because deleted users have no access
        _dbContext.Users.Remove(user);

        // the person and its contact details (the ones that aren't deleted yet) are soft deleted in the same save; like roles and grants they remain as history, nothing is erased
        var person = await _dbContext.People.GetEntityByIdAsync(id: user.PersonId, cancellationToken: cancellationToken);
        if (person != null)
        {
            var emailAddresses = await _dbContext.EmailAddresses.Where(x => x.PersonId == person.Id).ToListAsync(cancellationToken);
            var phoneNumbers = await _dbContext.PhoneNumbers.Where(x => x.PersonId == person.Id).ToListAsync(cancellationToken);
            _dbContext.RemovePerson(person, emailAddresses, phoneNumbers);
        }

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return UserErrors.ChangedConcurrently();
        }

        _logger.LogInformation(LogEventId, "User {UserId} deleted by user {CurrentUserId}", user.Id, request.CurrentUser.Id);

        return new Success();
    }
}
