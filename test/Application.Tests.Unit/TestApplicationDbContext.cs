using Desic.Application.Common.Interfaces;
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
using Desic.Shared.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;

namespace Desic.Application.Tests.Unit;

public class TestApplicationDbContext : DbContext, IApplicationDbContext
{
    private readonly bool _isSqlServer;

    public TestApplicationDbContext(DbContextOptions<TestApplicationDbContext> options) : base(options)
    {
        _isSqlServer = Database.ProviderName == "Microsoft.EntityFrameworkCore.SqlServer";
    }

    public Guid CreateSequentialGuid() => Guid.CreateSequentialGuid(forSqlServer: _isSqlServer);

    public void ClearChangeTracker() => ChangeTracker.Clear();

    // the database in memory has no transactions, see the integration tests
    public Task<IDbContextTransaction> BeginExclusiveTransactionAsync<T>(Guid id, CancellationToken cancellationToken) where T : BaseEntity => Task.FromResult(Mock.Of<IDbContextTransaction>());

    // alphabetized dbsets
    public DbSet<EmailAddress> EmailAddresses { get; set; }
    public DbSet<EntityType> EntityTypes { get; set; }
    public DbSet<IanaTimeZone> IanaTimeZones { get; set; }
    public DbSet<Iso3166Country> Iso3166Countries { get; set; }
    public DbSet<Label> Labels { get; set; }
    public DbSet<Person> People { get; set; }
    public DbSet<PhoneNumber> PhoneNumbers { get; set; }
    public DbSet<Process> Processes { get; set; }
    public DbSet<RolePermission> RolePermissions { get; set; }
    public DbSet<Role> Roles { get; set; }
    public DbSet<SystemStatus> SystemStatuses { get; set; }
    public DbSet<Tag> Tags { get; set; }
    public DbSet<UserAppearance> UserAppearances { get; set; }
    public DbSet<UserIdentity> UserIdentities { get; set; }
    public DbSet<UserListPreference> UserListPreferences { get; set; }
    public DbSet<UserPermission> UserPermissions { get; set; }
    public DbSet<UserRole> UserRoles { get; set; }
    public DbSet<User> Users { get; set; }
}
