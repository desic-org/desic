using Desic.Application.Authorization;
using Desic.Application.CldrLocales;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using Desic.Domain.People;
using DispatchR.Abstractions.Send;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.People.Update;

public sealed class UpdatePersonRequestHandler(ILogger<UpdatePersonRequestHandler> logger, IApplicationDbContext dbContext, ICldrLocales locales) : IRequestHandler<UpdatePersonRequest, Task<Result<PersonModel>>>
{
    private readonly ILogger<UpdatePersonRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;
    private readonly ICldrLocales _locales = locales;

    private const int LogEventId = LogEvents.UpdatePerson;
    private const string ProviderValueMessage = "This value comes from the identity provider and can't be changed";

    public async Task<Result<PersonModel>> Handle(UpdatePersonRequest request, CancellationToken cancellationToken)
    {
        var currentUser = request.CurrentUser;

        // tracked, so that only the values that actually change are saved (queries don't track by default)
        var person = await _dbContext.People.WhereNotDeleted().AsTracking().GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (person == null) return PersonErrors.NotFound(request.Id);

        var isOwn = person.Id == currentUser.PersonId;
        if (!isOwn && !currentUser.HasPermission(Permissions.People.Update)) return new PermissionRequiredError($"Permission required: {Permissions.People.Update}");

        // changing the person of an administrator is changing the administrator
        var userId = await _dbContext.Users.WhereNotDeleted().Where(x => x.PersonId == person.Id).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(cancellationToken);
        if (userId != null)
        {
            var cantChange = await _dbContext.CheckCanChangeUserAsync(currentUser, userId.Value, cancellationToken);
            if (cantChange != null) return cantChange;
        }

        if (person.Version != request.Version) return new VersionMismatchError();

        var model = request.Model;
        var failures = new List<ValidationFailure>();
        CheckProviderValue(failures, nameof(UpdatePerson.DisplayName), person.DisplayNameSource, person.DisplayName, model.DisplayName);
        CheckProviderValue(failures, nameof(UpdatePerson.GivenName), person.GivenNameSource, person.GivenName, model.GivenName);
        CheckProviderValue(failures, nameof(UpdatePerson.FamilyName), person.FamilyNameSource, person.FamilyName, model.FamilyName);
        CheckProviderValue(failures, nameof(UpdatePerson.Locale), person.LocaleSource, person.Locale, model.Locale);
        CheckProviderValue(failures, nameof(UpdatePerson.TimeZone), person.TimeZoneSource, person.TimeZone, model.TimeZone);
        // another value than the one from the identity provider already has its own error
        if (person.LocaleSource == ValueSource.User) failures.CheckLocale(_locales, current: person.Locale, requested: model.Locale);
        if (person.TimeZoneSource == ValueSource.User) await failures.CheckTimeZoneAsync(_dbContext, current: person.TimeZone, requested: model.TimeZone, cancellationToken);
        if (failures.Count > 0) return new ValidationError(failures);

        // the values from the identity provider are equal to the new ones here, so setting them changes nothing
        person.DisplayName = model.DisplayName;
        person.GivenName = model.GivenName;
        person.FamilyName = model.FamilyName;
        person.Locale = model.Locale;
        person.TimeZone = model.TimeZone;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken); // also sets the modified audit values and the new version (see AuditingInterceptor in Infrastructure)
        }
        catch (DbUpdateConcurrencyException)
        {
            // a concurrent request changed or deleted the person after it was loaded above
            return new VersionMismatchError();
        }

        _logger.LogInformation(LogEventId, "Person {PersonId} updated", person.Id);

        if (!isOwn && !currentUser.HasPermission(Permissions.People.ReadContactDetails)) return person.ToModel(userId: userId, emailAddresses: null, phoneNumbers: null);

        var emailAddresses = await _dbContext.EmailAddresses.WhereNotDeleted().Where(x => x.PersonId == person.Id).ToListAsync(cancellationToken);
        var phoneNumbers = await _dbContext.PhoneNumbers.WhereNotDeleted().Where(x => x.PersonId == person.Id).ToListAsync(cancellationToken);
        return person.ToModel(userId: userId, emailAddresses: emailAddresses, phoneNumbers: phoneNumbers);
    }

    private static void CheckProviderValue(List<ValidationFailure> failures, string propertyName, ValueSource source, string? current, string? requested)
    {
        if (source == ValueSource.IdentityProvider && current != requested) failures.Add(new ValidationFailure(propertyName, ProviderValueMessage));
    }
}
