using Desic.Application.Common.Interfaces;
using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Extensions;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.People;
using Desic.Domain.Roles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Desic.Infrastructure.Data.Interceptors;

// fills in the created/modified audit values (by the current actor, on the current time) when changes are saved, so use cases don't have to;
// values that were set explicitly in the unit of work (e.g. seeding as a process, test data with fixed dates) are left as they are:
// - added entities: created/modified are filled only while their "on" value is still unset (default)
// - modified entities: modified is filled only if its "on" value was not changed explicitly
// removed entities that support it (ISoftDeletable) are soft deleted instead of really deleted, with their deleted/modified values filled in the same way
// versioned entities (IVersioned) get a new version whenever they are saved (set here instead of by the database, since not every provider supports that, e.g. Sqlite)
// records that belong to a person (IPersonDetail) or a role (IRoleDetail) can only be saved together with a change to their person or role, since its version also covers them
// note: bulk operations (ExecuteUpdate/ExecuteDelete) bypass the change tracker and therefore this interceptor, so ExecuteDelete always really deletes and ExecuteUpdate needs to change the version itself
internal sealed class AuditingInterceptor(ICurrentActor currentActor, TimeProvider timeProvider) : SaveChangesInterceptor
{
    private readonly ICurrentActor _currentActor = currentActor;
    private readonly TimeProvider _timeProvider = timeProvider;

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ApplyAuditValues(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ApplyAuditValues(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static readonly string[] _softDeletePropertyNames =
    [
        nameof(ISoftDeletable.DeletedById), nameof(ISoftDeletable.DeletedByName), nameof(ISoftDeletable.DeletedByTypeId), nameof(ISoftDeletable.DeletedOn),
        nameof(IModifiable.ModifiedById), nameof(IModifiable.ModifiedByName), nameof(IModifiable.ModifiedByTypeId), nameof(IModifiable.ModifiedOn),
    ];

    private void ApplyAuditValues(DbContext? context)
    {
        if (context is null) return;
        var by = _currentActor.Actor;
        var on = _timeProvider.GetUtcNow().UtcDateTime; // the same value for every entity in the unit of work
        var entries = context.ChangeTracker.Entries().ToList(); // detects changes first, so IsModified below is accurate; copied because SoftDelete changes the state of entries
        CheckDetailsSavedWithOwner(entries); // before the loop, which changes states
        foreach (var entry in entries)
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    if (entry.Entity is ICreatable creatable && creatable.CreatedOn == default) creatable.SetCreatedBy(by, on);
                    if (entry.Entity is IModifiable addedModifiable && addedModifiable.ModifiedOn == default) addedModifiable.SetModifiedBy(by, on);
                    SetNewVersion(entry);
                    break;
                case EntityState.Modified:
                    if (entry.Entity is IModifiable modifiable && !entry.Property(nameof(IModifiable.ModifiedOn)).IsModified) modifiable.SetModifiedBy(by, on);
                    SetNewVersion(entry);
                    break;
                case EntityState.Deleted:
                    if (entry.Entity is ISoftDeletableEntity softDeletable) SoftDelete(entry, softDeletable, by, on);
                    break;
            }
        }
    }

    private static void CheckDetailsSavedWithOwner(List<EntityEntry> entries)
    {
        var changed = entries.Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).Select(x => x.Entity).ToList();
        var personIds = changed.OfType<Person>().Select(x => x.Id).ToHashSet();
        var roleIds = changed.OfType<Role>().Select(x => x.Id).ToHashSet();
        foreach (var entity in changed)
        {
            if (entity is IPersonDetail personDetail && !personIds.Contains(personDetail.PersonId)) throw NewException(entity, $"person {personDetail.PersonId}");
            if (entity is IRoleDetail roleDetail && !roleIds.Contains(roleDetail.RoleId)) throw NewException(entity, $"role {roleDetail.RoleId}");
        }

        static InvalidOperationException NewException(object entity, string owner)
            => new($"{entity.GetType().Name} {((BaseEntity)entity).Id} can only be saved together with a change to its {owner} (whose version covers it)");
    }

    private static void SoftDelete(EntityEntry entry, ISoftDeletableEntity entity, IReadOnlyMinimalEntity by, DateTime on)
    {
        var alreadyDeleted = entry.Property(nameof(ISoftDeletable.DeletedOn)).OriginalValue != null;
        var modifiedOn = entry.Property(nameof(IModifiable.ModifiedOn));
        var modifiedExplicitly = !Equals(modifiedOn.CurrentValue, modifiedOn.OriginalValue);

        entry.State = EntityState.Unchanged; // instead of Modified, which would overwrite every column
        if (alreadyDeleted) return; // keep who deleted it first

        if (entity.DeletedOn == null) entity.SetDeletedBy(by, on);
        if (!modifiedExplicitly) entity.SetModifiedBy(by, on);
        foreach (var name in _softDeletePropertyNames) entry.Property(name).IsModified = true;
        SetNewVersion(entry);
    }

    // the original value is kept, which is what the one in the database is compared to
    private static void SetNewVersion(EntityEntry entry)
    {
        if (entry.Entity is IVersioned) entry.Property(nameof(IVersioned.Version)).CurrentValue = Guid.NewGuid(); // only needs to differ, so it doesn't have to be sequential
    }
}
