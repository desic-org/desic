using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.People.IdentityProvider;
using Desic.Domain.Common.Extensions;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;
using Desic.Domain.UserIdentities;
using Desic.Domain.Users;
using DispatchR.Abstractions.Send;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Register;

public sealed class RegisterUserRequestHandler(ILogger<RegisterUserRequestHandler> logger, IApplicationDbContext dbContext, TimeProvider timeProvider) : IRequestHandler<RegisterUserRequest, Task<Result<UserModel>>>
{
    private readonly ILogger<RegisterUserRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;
    private readonly TimeProvider _timeProvider = timeProvider;

    private const int LogEventId = LogEvents.RegisterUser;

    public async Task<Result<UserModel>> Handle(RegisterUserRequest request, CancellationToken cancellationToken)
    {
        // the request has already been validated by RegisterUserRequestValidator (run by the ValidationBehavior mediator pipeline)

        var conflict = await FindConflict(request, cancellationToken);
        if (conflict != null) return conflict;

        var userId = _dbContext.CreateSequentialGuid();
        var person = new Person { Id = _dbContext.CreateSequentialGuid() };
        var user = new User
        {
            Id = userId,
            IsActive = true,
            Username = request.Model.Username,
            PersonId = person.Id,
        };
        var identity = new UserIdentity
        {
            Id = _dbContext.CreateSequentialGuid(),
            Issuer = request.Identity.Issuer,
            Subject = request.Identity.Subject,
            UserId = user.Id,
            ProfileHash = request.Profile.Hash,
            ProfileTokenIssuedOn = request.Profile.TokenIssuedOn,
        };
        var emailAddresses = new List<EmailAddress>();
        var phoneNumbers = new List<PhoneNumber>();
        _dbContext.Apply(person, emailAddresses, phoneNumbers, request.Profile, isNew: true);

        // the browser's values where the login has none; they are the user's own, so a later token can replace them and the profile's hash doesn't include them
        var droppedBrowserValues = new List<string>();
        person.Locale ??= IdentityProviderProfile.NormalizeLocale(request.Model.Locale, droppedBrowserValues);
        person.TimeZone ??= IdentityProviderProfile.NormalizeTimeZone(request.Model.TimeZone, droppedBrowserValues);

        // set explicitly (instead of by the AuditingInterceptor) because the new user is the one registering
        var on = _timeProvider.GetUtcNow().UtcDateTime;
        user.SetCreatedAndModifiedBy(by: user, on: on);
        person.SetCreatedAndModifiedBy(by: user, on: on);
        identity.SetCreatedBy(by: user, on: on);
        foreach (var emailAddress in emailAddresses) emailAddress.SetCreatedAndModifiedBy(by: user, on: on);
        foreach (var phoneNumber in phoneNumbers) phoneNumber.SetCreatedAndModifiedBy(by: user, on: on);

        _dbContext.People.Add(person);
        _dbContext.Users.Add(user);
        _dbContext.UserIdentities.Add(identity);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintException)
        {
            // a concurrent request took the username or registered the same login after the check above;
            // checked again because not every provider identifies the violated constraint (e.g. Sqlite)
            conflict = await FindConflict(request, cancellationToken);
            if (conflict == null) throw;
            return conflict;
        }

        _logger.LogInformation(LogEventId, "User {UserId} registered", user.Id);
        // only the names of the values, never the values (personal data)
        if (request.Profile.DroppedValues.Count > 0) _logger.LogDebug(LogEventId, "Values of the login of user {UserId} were dropped as invalid: {DroppedValues}", user.Id, string.Join(", ", request.Profile.DroppedValues));
        if (droppedBrowserValues.Count > 0) _logger.LogDebug(LogEventId, "Values of the browser of user {UserId} were dropped as invalid: {DroppedValues}", user.Id, string.Join(", ", droppedBrowserValues));

        return user.ToModel(displayName: person.DisplayName);
    }

    private async Task<ConflictError?> FindConflict(RegisterUserRequest request, CancellationToken cancellationToken)
    {
        // regardless of the state of the linked user, so a disabled or deleted user can't regain access by registering again
        if (await _dbContext.UserIdentities.AnyAsync(x => x.Issuer == request.Identity.Issuer && x.Subject == request.Identity.Subject, cancellationToken))
        {
            _logger.LogDebug(LogEventId, "The login is already registered");
            return new ConflictError(ConflictReason.AlreadyRegistered, "This login is already registered");
        }

        // soft deleted users are included because usernames remain reserved after deletion (and are covered by the unique index)
        if (await _dbContext.Users.IncludingDeletedUnchecked().AnyAsync(x => x.Username == request.Model.Username, cancellationToken))
        {
            _logger.LogDebug(LogEventId, "A user with username '{Username}' already exists", request.Model.Username);
            return UserErrors.UsernameExists(request.Model.Username);
        }

        return null;
    }
}
