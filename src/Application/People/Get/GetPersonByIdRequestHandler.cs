using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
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

        var person = await _dbContext.People.GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (person == null)
        {
            _logger.LogDebug(LogEventId, "Person with id {PersonId} not found", request.Id);
            return PersonErrors.NotFound(request.Id);
        }

        var userId = await _dbContext.Users.Where(x => x.PersonId == person.Id).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(cancellationToken);
        if (!isOwn && !currentUser.HasPermission(Permissions.People.ReadContactDetails)) return person.ToModel(userId: userId, emailAddresses: null, phoneNumbers: null);

        var emailAddresses = await _dbContext.EmailAddresses.Where(x => x.PersonId == person.Id).ToListAsync(cancellationToken);
        var phoneNumbers = await _dbContext.PhoneNumbers.Where(x => x.PersonId == person.Id).ToListAsync(cancellationToken);
        return person.ToModel(userId: userId, emailAddresses: emailAddresses, phoneNumbers: phoneNumbers);
    }
}
