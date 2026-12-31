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
using Desic.Infrastructure.Data.Common.Extensions;
using Desic.Infrastructure.Data.Configurations;
using Desic.Infrastructure.Data.Interceptors;
using Desic.Shared.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Desic.Infrastructure.Data;

public class ApplicationDbContext : DbContext, IApplicationDbContext
{
    private readonly bool _providerIsSqlServer;

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
        _providerIsSqlServer = Database.IsSqlServer();
    }

    public Guid CreateSequentialGuid() => Guid.CreateSequentialGuid(forSqlServer: _providerIsSqlServer);

    public void ClearChangeTracker() => ChangeTracker.Clear();

    public Task<IDbContextTransaction> BeginExclusiveTransactionAsync<T>(Guid id, CancellationToken cancellationToken) where T : BaseEntity
        => Database.BeginExclusiveTransactionAsync($"{typeof(T).Name}:{id}", cancellationToken);

    // note: when adding a new DbSet<T> also add it to the IApplicationDbContext inside the Application project (if it needs to use it)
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

    public const string AppSchema = "app"; // application can perform all dml operations (select, insert, update, delete) in this schema
    public const string RefSchema = "ref"; // application can perform only read operations (select) in this schema

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);
        optionsBuilder.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking); // queries should use AsTracking() when necessary
        optionsBuilder.AddInterceptors(SoftDeleteChoiceInterceptor.Instance); // here, so that it is also there without dependency injection
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        var collation = Database.TextCollation();
        if (collation != null) configurationBuilder.Properties<string>().UseCollation(collation); // a collation on the property itself wins
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        if (Database.SupportsSchemas()) modelBuilder.HasDefaultSchema(AppSchema);
        // alphabetized entity configurations
        modelBuilder.ApplyConfiguration(new EmailAddressConfiguration(Database));
        modelBuilder.ApplyConfiguration(new EntityTypeConfiguration(Database));
        modelBuilder.ApplyConfiguration(new IanaTimeZoneConfiguration(Database));
        modelBuilder.ApplyConfiguration(new Iso3166CountryConfiguration(Database));
        modelBuilder.ApplyConfiguration(new LabelConfiguration(Database));
        modelBuilder.ApplyConfiguration(new PersonConfiguration(Database));
        modelBuilder.ApplyConfiguration(new PhoneNumberConfiguration(Database));
        modelBuilder.ApplyConfiguration(new ProcessConfiguration(Database));
        modelBuilder.ApplyConfiguration(new RoleConfiguration(Database));
        modelBuilder.ApplyConfiguration(new RolePermissionConfiguration(Database));
        modelBuilder.ApplyConfiguration(new SystemStatusConfiguration(Database));
        modelBuilder.ApplyConfiguration(new TagConfiguration(Database));
        modelBuilder.ApplyConfiguration(new UserAppearanceConfiguration(Database));
        modelBuilder.ApplyConfiguration(new UserConfiguration(Database));
        modelBuilder.ApplyConfiguration(new UserIdentityConfiguration(Database));
        modelBuilder.ApplyConfiguration(new UserListPreferenceConfiguration(Database));
        modelBuilder.ApplyConfiguration(new UserPermissionConfiguration(Database));
        modelBuilder.ApplyConfiguration(new UserRoleConfiguration(Database));
        modelBuilder.SetConcurrencyTokenForAllVersionedEntities();
        modelBuilder.SetUtcValueConverterForAllDateTimeProperties();
    }
}