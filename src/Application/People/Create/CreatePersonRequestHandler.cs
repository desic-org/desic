using Desic.Application.CldrLocales;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Domain.People;
using DispatchR.Abstractions.Send;
using FluentValidation.Results;
using Microsoft.Extensions.Logging;

namespace Desic.Application.People.Create;

public sealed class CreatePersonRequestHandler(ILogger<CreatePersonRequestHandler> logger, IApplicationDbContext dbContext, ICldrLocales locales) : IRequestHandler<CreatePersonRequest, Task<Result<CreatePersonResult>>>
{
    private readonly ILogger<CreatePersonRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;
    private readonly ICldrLocales _locales = locales;

    private const int LogEventId = LogEvents.CreatePerson;

    public async Task<Result<CreatePersonResult>> Handle(CreatePersonRequest request, CancellationToken cancellationToken)
    {
        // the request has already been validated by CreatePersonRequestValidator (run by the ValidationBehavior mediator pipeline)
        var model = request.Model;

        var failures = new List<ValidationFailure>();
        failures.CheckLocale(_locales, current: null, requested: model.Locale);
        await failures.CheckTimeZoneAsync(_dbContext, current: null, requested: model.TimeZone, cancellationToken);
        if (failures.Count > 0) return new ValidationError(failures);

        var person = new Person
        {
            Id = _dbContext.CreateSequentialGuid(),
            DisplayName = model.DisplayName,
            GivenName = model.GivenName,
            FamilyName = model.FamilyName,
            Locale = model.Locale,
            TimeZone = model.TimeZone,
        };
        // the created/modified audit values are filled in when the changes are saved (see AuditingInterceptor in Infrastructure)

        _dbContext.People.Add(person);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogDebug(LogEventId, "Person was successfully persisted with id = {PersonId}", person.Id);

        var result = new CreatePersonResult { Id = person.Id, Version = person.Version };

        if (!request.ReturnRepresentation) return result;

        result.Model = person.ToModel(userId: null, emailAddresses: null, phoneNumbers: null);

        return result;
    }
}
