using Desic.Domain.Common.Entities;
using Desic.Domain.EmailAddresses;
using Desic.Domain.EntityTypes;
using Desic.Domain.IanaTimeZones;
using Desic.Domain.Iso3166Countries;
using Desic.Domain.Labels;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;
using Desic.Domain.Processes;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Desic.Domain.SystemStatuses;
using Desic.Domain.Tags;
using Desic.Domain.UserAppearances;
using Desic.Domain.UserIdentities;
using Desic.Domain.UserListPreferences;
using Desic.Domain.UserPermissions;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Desic.Application.Common.Interfaces;

public interface IApplicationDbContext : IBaseDbContext
{
    Guid CreateSequentialGuid();

    // for a request that runs a second use case on the same scoped context, so that it reads the database and not the entities the first one tracked
    void ClearChangeTracker();

    // a transaction that only one use case at a time can have for this record, another one that asks for it waits; nothing is saved without CommitAsync
    // with SQL Server, what doesn't ask for it can still change the record and what belongs to it; with sqlite everything else that saves something waits too, so keep it short
    Task<IDbContextTransaction> BeginExclusiveTransactionAsync<T>(Guid id, CancellationToken cancellationToken) where T : BaseEntity;

    // alphabetized dbsets
    DbSet<EmailAddress> EmailAddresses { get; }
    DbSet<EntityType> EntityTypes { get; }
    DbSet<IanaTimeZone> IanaTimeZones { get; }
    DbSet<Iso3166Country> Iso3166Countries { get; }
    DbSet<Label> Labels { get; }
    DbSet<Person> People { get; }
    DbSet<PhoneNumber> PhoneNumbers { get; }
    DbSet<Process> Processes { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<Role> Roles { get; }
    DbSet<SystemStatus> SystemStatuses { get; }
    DbSet<Tag> Tags { get; }
    DbSet<UserAppearance> UserAppearances { get; }
    DbSet<UserIdentity> UserIdentities { get; }
    DbSet<UserListPreference> UserListPreferences { get; }
    DbSet<UserPermission> UserPermissions { get; }
    DbSet<UserRole> UserRoles { get; }
    DbSet<User> Users { get; }
}
