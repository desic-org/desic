using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.People.Delete;

public sealed class DeletePersonRequestHandler(ILogger<DeletePersonRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<DeletePersonRequest, Task<Result<Success>>>
{
    private readonly ILogger<DeletePersonRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.DeletePerson;

    public async Task<Result<Success>> Handle(DeletePersonRequest request, CancellationToken cancellationToken)
    {
        var person = await _dbContext.People.WhereNotDeleted().GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (person == null) return PersonErrors.NotFound(request.Id);

        // the person of a user is deleted with the user (so one of a deleted user is already gone above); there is no administrator rule here because this is always a conflict for an administrator's person
        if (await _dbContext.Users.WhereNotDeleted().AnyAsync(x => x.PersonId == person.Id, cancellationToken)) return new ConflictError(ConflictReason.PersonHasUser, "The person belongs to a user, delete the user instead");

        _dbContext.People.Remove(person); // soft deleted (see AuditingInterceptor in Infrastructure); the email addresses and phone numbers stay as they are

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return PersonErrors.ChangedConcurrently();
        }

        _logger.LogInformation(LogEventId, "Person {PersonId} deleted", person.Id);

        return new Success();
    }
}
