using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.People.Get;

public sealed class GetPersonByIdRequestHandler(ILogger<GetPersonByIdRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<GetPersonByIdRequest, Task<Result<PersonModel>>>
{
    private readonly ILogger<GetPersonByIdRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.GetPerson;

    public async Task<Result<PersonModel>> Handle(GetPersonByIdRequest request, CancellationToken cancellationToken)
    {
        var currentUser = request.CurrentUser;
        var isOwn = request.Id == currentUser.PersonId;
        if (!isOwn && !currentUser.HasPermission(Permissions.People.Read)) return new PermissionRequiredError($"Permission required: {Permissions.People.Read}");

        var people = _dbContext.People.WithDeleted(request.Deleted, currentUser, Permissions.People.ReadDeleted, _logger, LogEventId, request.Id);
        if (people.IsFailure) return people.Error;

        // a person and their user are always deleted together
        var found = await people.Value.GetEntityByIdQuery(request.Id)
            .Select(x => new { Person = x, UserId = _dbContext.Users.IgnoreSoftDeleteFilter().Where(u => u.PersonId == x.Id).Select(u => (Guid?)u.Id).FirstOrDefault() })
            .FirstOrDefaultAsync(cancellationToken);
        if (found == null)
        {
            _logger.LogDebug(LogEventId, "Person with id {PersonId} not found", request.Id);
            return PersonErrors.NotFound(request.Id);
        }

        var (person, userId) = (found.Person, found.UserId);
        if (!isOwn && !currentUser.HasPermission(Permissions.People.ReadContactDetails)) return person.ToModel(userId: userId, emailAddresses: null, phoneNumbers: null);

        // the ones that were deleted together with the person (in the same save, so on the same date), not the ones that were removed before; for a person who isn't deleted both dates are null
        var emailAddresses = await _dbContext.EmailAddresses.IgnoreSoftDeleteFilter().Where(x => x.PersonId == person.Id && x.DeletedOn == person.DeletedOn).ToListAsync(cancellationToken);
        var phoneNumbers = await _dbContext.PhoneNumbers.IgnoreSoftDeleteFilter().Where(x => x.PersonId == person.Id && x.DeletedOn == person.DeletedOn).ToListAsync(cancellationToken);
        return person.ToModel(userId: userId, emailAddresses: emailAddresses, phoneNumbers: phoneNumbers);
    }
}
