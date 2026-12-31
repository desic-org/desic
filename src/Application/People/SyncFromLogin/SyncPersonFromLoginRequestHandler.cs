using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.People.IdentityProvider;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.People.SyncFromLogin;

// never logs values, only ids: they are personal data
public sealed class SyncPersonFromLoginRequestHandler(ILogger<SyncPersonFromLoginRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<SyncPersonFromLoginRequest, Task<Result<Success>>>
{
    private readonly ILogger<SyncPersonFromLoginRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.SyncPersonFromLogin;

    public async Task<Result<Success>> Handle(SyncPersonFromLoginRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await Sync(request, cancellationToken);
        }
        finally
        {
            // a save that failed (a lost race) leaves the changes tracked, which a later save of the same context would write
            _dbContext.ClearChangeTracker();
        }
    }

    private async Task<Result<Success>> Sync(SyncPersonFromLoginRequest request, CancellationToken cancellationToken)
    {
        var profile = request.Profile;
        var personId = request.CurrentUser.PersonId;

        // the person is read before the identity: a newer sync that commits in between is then either seen on the identity (the profile is no longer to be applied)
        // or changes the person's version, which makes this save fail (the version is also changed when nothing of the person changed, see below); read the other way round, this sync could save the older values over the newer ones
        // tracked, so that only the values that actually change are saved (queries don't track by default)
        var person = await _dbContext.People.WhereNotDeleted().AsTracking().FirstOrDefaultAsync(x => x.Id == personId, cancellationToken);
        if (person == null)
        {
            _logger.LogWarning(LogEventId, "Person {PersonId} of login {LoginId} not found, its profile was not applied", personId, request.CurrentUser.LoginId);
            return new Success();
        }

        var identity = await _dbContext.UserIdentities.AsTracking().FirstOrDefaultAsync(x => x.Id == request.CurrentUser.LoginId, cancellationToken);
        if (identity == null || !profile.ShouldReplace(identity.ProfileHash, identity.ProfileTokenIssuedOn))
        {
            // another request already applied this or a newer profile
            return new Success();
        }

        // only the names of the values, never the values (personal data); here and not on every request, since a profile that is not to be applied returned above
        if (profile.DroppedValues.Count > 0) _logger.LogDebug(LogEventId, "Values of login {LoginId} were dropped as invalid: {DroppedValues}", identity.Id, string.Join(", ", profile.DroppedValues));

        // the rows that aren't deleted, all tracked so that every change is saved together with the person
        var emailAddresses = await _dbContext.EmailAddresses.WhereNotDeleted().AsTracking().Where(x => x.PersonId == personId).ToListAsync(cancellationToken);
        var phoneNumbers = await _dbContext.PhoneNumbers.WhereNotDeleted().AsTracking().Where(x => x.PersonId == personId).ToListAsync(cancellationToken);

        var changed = _dbContext.Apply(person, emailAddresses, phoneNumbers, profile, isNew: false);
        // a new version also when no value of the person changed: the identity (hash and issue time) is saved either way, and an older sync that read the person before this one
        // would otherwise find the same version and overwrite the newer values
        person.Version = Guid.NewGuid();
        identity.ProfileHash = profile.Hash;
        identity.ProfileTokenIssuedOn = profile.TokenIssuedOn; // only missing when the login never applied a profile (ShouldReplace)

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken); // the version of the person also covers its rows (see AuditingInterceptor in Infrastructure)
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // a concurrent request changed the person after it was loaded above; nothing of this profile was saved (its hash neither, so the next request with this token applies it if it is still newer)
            _logger.LogDebug(LogEventId, ex, "Person {PersonId} was changed concurrently, its profile was not applied", personId);
            return new Success();
        }

        if (changed) _logger.LogInformation(LogEventId, "Person {PersonId} updated from login {LoginId}", personId, identity.Id);
        else _logger.LogDebug(LogEventId, "Person {PersonId} already had the values of login {LoginId}", personId, identity.Id);

        return new Success();
    }
}
