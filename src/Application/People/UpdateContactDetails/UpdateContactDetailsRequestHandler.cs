using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;
using DispatchR.Abstractions.Send;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.People.UpdateContactDetails;

public sealed class UpdateContactDetailsRequestHandler(ILogger<UpdateContactDetailsRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<UpdateContactDetailsRequest, Task<Result<PersonModel>>>
{
    private readonly ILogger<UpdateContactDetailsRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.UpdateContactDetails;

    public async Task<Result<PersonModel>> Handle(UpdateContactDetailsRequest request, CancellationToken cancellationToken)
    {
        var currentUser = request.CurrentUser;

        // tracked, so that only the values that actually change are saved (queries don't track by default)
        var person = await _dbContext.People.WhereNotDeleted().AsTracking().GetEntityByIdAsync(id: request.PersonId, cancellationToken: cancellationToken);
        if (person == null) return PersonErrors.NotFound(request.PersonId);

        // the endpoint requires both permissions; the use case also lets people change their own contact details
        if (person.Id != currentUser.PersonId)
        {
            if (!currentUser.HasPermission(Permissions.People.Update)) return new PermissionRequiredError($"Permission required: {Permissions.People.Update}");
            if (!currentUser.HasPermission(Permissions.People.ReadContactDetails)) return new PermissionRequiredError($"Permission required: {Permissions.People.ReadContactDetails}");
        }

        // changing the contact details of an administrator is changing the administrator
        var userId = await _dbContext.Users.WhereNotDeleted().Where(x => x.PersonId == person.Id).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(cancellationToken);
        if (userId != null)
        {
            var cantChange = await _dbContext.CheckCanChangeUserAsync(currentUser, userId.Value, cancellationToken);
            if (cantChange != null) return cantChange;
        }

        if (person.Version != request.Version) return new VersionMismatchError();

        // tracked, and only the rows that aren't deleted (the default filter); the lists are changed in place to what is returned
        var emailAddresses = await _dbContext.EmailAddresses.WhereNotDeleted().AsTracking().Where(x => x.PersonId == person.Id).ToListAsync(cancellationToken);
        var phoneNumbers = await _dbContext.PhoneNumbers.WhereNotDeleted().AsTracking().Where(x => x.PersonId == person.Id).ToListAsync(cancellationToken);

        var model = request.Model;
        var failures = new List<ValidationFailure>();
        CheckProviderRowsKept(failures, nameof(UpdateContactDetails.EmailAddresses), "email address", emailAddresses.Where(x => x.Source == ValueSource.IdentityProvider).Select(x => x.Address), model.EmailAddresses.Select(x => x.Address), StringComparison.OrdinalIgnoreCase);
        CheckProviderRowsKept(failures, nameof(UpdateContactDetails.PhoneNumbers), "phone number", phoneNumbers.Where(x => x.Source == ValueSource.IdentityProvider).Select(x => x.Number), model.PhoneNumbers.Select(x => x.Number), StringComparison.Ordinal);
        if (failures.Count > 0) return new ValidationError(failures);

        var changed = ReplaceEmailAddresses(person, emailAddresses, model.EmailAddresses);
        changed |= ReplacePhoneNumbers(person, phoneNumbers, model.PhoneNumbers);

        if (changed)
        {
            // the version of the person also covers its rows, and the rows can only be saved together with a change to the person (see AuditingInterceptor in Infrastructure)
            person.Version = Guid.NewGuid();

            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // a concurrent request changed or deleted the person (or one of its rows) after it was loaded above
                return new VersionMismatchError();
            }

            _logger.LogInformation(LogEventId, "Contact details of person {PersonId} updated", person.Id);
        }

        return person.ToModel(userId: userId, emailAddresses: emailAddresses, phoneNumbers: phoneNumbers);
    }

    // a value of the identity provider can only be removed by that provider
    private static void CheckProviderRowsKept(List<ValidationFailure> failures, string propertyName, string description, IEnumerable<string> providerValues, IEnumerable<string> requestedValues, StringComparison comparison)
    {
        var requested = requestedValues.ToList();
        if (providerValues.Any(provider => !requested.Exists(x => string.Equals(x, provider, comparison)))) failures.Add(new ValidationFailure(propertyName, $"The {description} that comes from the identity provider can't be removed"));
    }

    // a row of the identity provider matches a requested address ignoring case and keeps its text, source and verified flag; a row of the user only matches exactly, so another case replaces it
    private bool ReplaceEmailAddresses(Person person, List<EmailAddress> rows, IReadOnlyList<UpdateEmailAddress> items)
    {
        var changed = false;
        var unmatched = items.ToList();

        foreach (var row in rows.Where(x => x.Source == ValueSource.IdentityProvider))
        {
            var item = unmatched.First(x => string.Equals(x.Address, row.Address, StringComparison.OrdinalIgnoreCase)); // there is one, see CheckProviderRowsKept
            unmatched.Remove(item);
            if (row.IsPrimary != item.IsPrimary)
            {
                row.IsPrimary = item.IsPrimary;
                changed = true;
            }
        }

        foreach (var row in rows.Where(x => x.Source != ValueSource.IdentityProvider).ToList())
        {
            var item = unmatched.Find(x => string.Equals(x.Address, row.Address, StringComparison.Ordinal));
            if (item == null)
            {
                _dbContext.EmailAddresses.Remove(row); // soft deleted (see AuditingInterceptor in Infrastructure)
                rows.Remove(row);
                changed = true;
                continue;
            }
            unmatched.Remove(item);
            if (row.IsPrimary != item.IsPrimary)
            {
                row.IsPrimary = item.IsPrimary;
                changed = true;
            }
        }

        foreach (var item in unmatched)
        {
            var row = new EmailAddress { Id = _dbContext.CreateSequentialGuid(), PersonId = person.Id, Address = item.Address, IsPrimary = item.IsPrimary }; // the user's own and unverified
            _dbContext.EmailAddresses.Add(row);
            rows.Add(row);
            changed = true;
        }

        return changed;
    }

    // as for the email addresses, but numbers are always compared exactly
    private bool ReplacePhoneNumbers(Person person, List<PhoneNumber> rows, IReadOnlyList<UpdatePhoneNumber> items)
    {
        var changed = false;
        var unmatched = items.ToList();

        foreach (var row in rows.Where(x => x.Source == ValueSource.IdentityProvider))
        {
            var item = unmatched.First(x => string.Equals(x.Number, row.Number, StringComparison.Ordinal)); // there is one, see CheckProviderRowsKept
            unmatched.Remove(item);
            if (row.IsPrimary != item.IsPrimary)
            {
                row.IsPrimary = item.IsPrimary;
                changed = true;
            }
        }

        foreach (var row in rows.Where(x => x.Source != ValueSource.IdentityProvider).ToList())
        {
            var item = unmatched.Find(x => string.Equals(x.Number, row.Number, StringComparison.Ordinal));
            if (item == null)
            {
                _dbContext.PhoneNumbers.Remove(row); // soft deleted (see AuditingInterceptor in Infrastructure)
                rows.Remove(row);
                changed = true;
                continue;
            }
            unmatched.Remove(item);
            if (row.IsPrimary != item.IsPrimary)
            {
                row.IsPrimary = item.IsPrimary;
                changed = true;
            }
        }

        foreach (var item in unmatched)
        {
            var row = new PhoneNumber { Id = _dbContext.CreateSequentialGuid(), PersonId = person.Id, Number = item.Number, IsPrimary = item.IsPrimary }; // the user's own and unverified
            _dbContext.PhoneNumbers.Add(row);
            rows.Add(row);
            changed = true;
        }

        return changed;
    }
}
