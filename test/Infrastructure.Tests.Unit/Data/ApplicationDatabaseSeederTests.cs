using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;
using Desic.Domain.Labels;
using Desic.Domain.Roles;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.EntityTypes;
using Desic.Infrastructure.Data.IanaTimeZones;
using Desic.Infrastructure.Data.Iso3166Countries;
using Desic.Infrastructure.Data.Labels;
using Desic.Infrastructure.Data.Roles;
using Desic.Infrastructure.Data.TestData;
using Desic.Infrastructure.Data.TestData.People;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Infrastructure.Data.UserRoles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Desic.Infrastructure.Tests.Unit.Data;

// uses the real table seeders (each also has its own tests) against an in memory sqlite database, which (unlike the efcore in memory
// provider) supports ExecuteUpdate/ExecuteDelete and enforces foreign keys
public class ApplicationDatabaseSeederTests : ApplicationDbContextImSqliteDependencyTests
{
    private const int IanaTimeZonesCount = 419;
    private const int Iso3166CountriesCount = 249;
    private const int TestUsersCount = 7;

    [Theory]
    [InlineData(SeedApplicationDatabaseMethod.Fast)]
    [InlineData(SeedApplicationDatabaseMethod.Full)]
    public async Task SeedAsync_AllEnabled_AllTablesSeededAndProcessCompleted(SeedApplicationDatabaseMethod method)
    {
        // arrange
        var seeder = NewSeeder(NewOptions(method: method));

        // act
        await seeder.SeedAsync(TestContext.Current.CancellationToken);

        // assert
        (await DbContext.EntityTypes.CountAsync(TestContext.Current.CancellationToken)).Should().Be(SystemEntityTypes.AllAsEntities().Count());
        (await DbContext.Labels.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken)).Should().Be(SystemLabels.AllAsEntities().Count());
        (await DbContext.Iso3166Countries.WhereNotDeleted().CountAsync(TestContext.Current.CancellationToken)).Should().Be(Iso3166CountriesCount);
        (await DbContext.IanaTimeZones.WhereNotDeleted().CountAsync(TestContext.Current.CancellationToken)).Should().Be(IanaTimeZonesCount);
        (await DbContext.IanaTimeZones.WhereNotDeleted().CountAsync(x => x.CountryId == null, TestContext.Current.CancellationToken)).Should().Be(1); // UTC
        (await DbContext.Roles.WhereNotDeleted().CountAsync(TestContext.Current.CancellationToken)).Should().Be(SystemRoles.All().Count());
        (await DbContext.Users.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken)).Should().Be(TestUsersCount);
        var process = await DbContext.Processes.WhereNotDeleted().SingleAsync(TestContext.Current.CancellationToken);
        process.CompletedOn.Should().NotBeNull();
        process.FailedOn.Should().BeNull();
    }

    [Theory]
    [InlineData(SeedApplicationDatabaseMethod.Fast)] // skips tables that already have records
    [InlineData(SeedApplicationDatabaseMethod.Full)]
    public async Task SeedAsync_AdministratorConfigured_TestUsersAndAdministratorSeeded(SeedApplicationDatabaseMethod method)
    {
        // arrange
        var options = NewOptions(method: method);
        options.Value.Administrator = new SeedApplicationDatabaseAdministratorOptions { Issuer = "issuer", Subject = "subject", Username = "administrator" };

        // act
        await NewSeeder(options).SeedAsync(TestContext.Current.CancellationToken);

        // assert
        (await DbContext.Users.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken)).Should().Be(TestUsersCount + 1);
        (await DbContext.UserRoles.WhereNotDeleted().CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
    }

    [Theory]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, true)] // test data disabled
    [InlineData(true, true, true, false)]
    public async Task SeedAsync_TableOrTestDataDisabled_OnlyEnabledTablesSeeded(bool iso3166CountriesEnabled, bool ianaTimeZonesEnabled, bool testEnabled, bool testUsersEnabled)
    {
        // arrange
        var options = NewOptions(testEnabled: testEnabled);
        options.Value.Iso3166Countries!.Enabled = iso3166CountriesEnabled;
        options.Value.IanaTimeZones!.Enabled = ianaTimeZonesEnabled;
        options.Value.Test!.Users!.Enabled = testUsersEnabled;
        var seeder = NewSeeder(options);

        // act
        await seeder.SeedAsync(TestContext.Current.CancellationToken);

        // assert
        (await DbContext.EntityTypes.AnyAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
        (await DbContext.Labels.IncludingDeletedUnchecked().AnyAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
        (await DbContext.Iso3166Countries.WhereNotDeleted().AnyAsync(TestContext.Current.CancellationToken)).Should().Be(iso3166CountriesEnabled);
        (await DbContext.IanaTimeZones.WhereNotDeleted().AnyAsync(TestContext.Current.CancellationToken)).Should().Be(ianaTimeZonesEnabled);
        (await DbContext.IanaTimeZones.WhereNotDeleted().AnyAsync(x => x.CountryId != null, TestContext.Current.CancellationToken)).Should().Be(ianaTimeZonesEnabled && iso3166CountriesEnabled);
        (await DbContext.Users.IncludingDeletedUnchecked().AnyAsync(TestContext.Current.CancellationToken)).Should().Be(testEnabled && testUsersEnabled);
        (await DbContext.Processes.WhereNotDeleted().SingleAsync(TestContext.Current.CancellationToken)).CompletedOn.Should().NotBeNull();
    }

    [Theory]
    [InlineData(SeedApplicationDatabaseMethod.Fast, false)]
    [InlineData(SeedApplicationDatabaseMethod.Full, true)]
    public async Task SeedAsync_ExistingDataWithSpecifiedMethod_ExistingDataOnlyUpdatedByFullMethod(SeedApplicationDatabaseMethod method, bool expectUpdated)
    {
        // arrange
        const string changedName = "Changed";
        await SeedProcessDependencies(entityTypeNameChange: changedName); // existing data
        var options = NewOptions(tablesEnabled: false);
        options.Value.EntityTypes!.Enabled = true;
        options.Value.EntityTypes.Method = method;
        var seeder = NewSeeder(options);

        // act
        await seeder.SeedAsync(TestContext.Current.CancellationToken);

        // assert
        var entityType = await DbContext.EntityTypes.SingleAsync(x => x.Id == SystemEntityTypes.Process.Id, TestContext.Current.CancellationToken);
        entityType.Name.Should().Be(expectUpdated ? SystemEntityTypes.Process.Name : changedName);
    }

    [Theory]
    [InlineData(null, null, false)] // DefaultSeedingMethod (fast)
    [InlineData(null, SeedApplicationDatabaseMethod.Full, true)] // top level method
    [InlineData(SeedApplicationDatabaseMethod.Fast, SeedApplicationDatabaseMethod.Full, false)] // table method overrides
    [InlineData(SeedApplicationDatabaseMethod.Full, SeedApplicationDatabaseMethod.Fast, true)]
    public async Task SeedAsync_EntityTypesMethodNotSpecified_TopLevelMethodThenDefaultUsed(SeedApplicationDatabaseMethod? entityTypesMethod, SeedApplicationDatabaseMethod? topLevelMethod, bool expectFull)
    {
        // arrange
        const string changedName = "Changed";
        await SeedProcessDependencies(entityTypeNameChange: changedName); // existing data, only updated by the full method
        var options = NewOptions(tablesEnabled: false);
        options.Value.Method = topLevelMethod;
        options.Value.EntityTypes!.Enabled = true;
        options.Value.EntityTypes.Method = entityTypesMethod;

        // act
        await NewSeeder(options).SeedAsync(TestContext.Current.CancellationToken);

        // assert
        (await DbContext.EntityTypes.SingleAsync(x => x.Id == SystemEntityTypes.Process.Id, TestContext.Current.CancellationToken)).Name.Should().Be(expectFull ? SystemEntityTypes.Process.Name : changedName);
    }

    [Theory]
    [InlineData(null, null, null, false)] // DefaultSeedingMethod (fast)
    [InlineData(null, null, SeedApplicationDatabaseMethod.Full, true)] // top level method
    [InlineData(null, SeedApplicationDatabaseMethod.Full, SeedApplicationDatabaseMethod.Fast, true)] // test section method overrides
    [InlineData(SeedApplicationDatabaseMethod.Fast, SeedApplicationDatabaseMethod.Full, SeedApplicationDatabaseMethod.Full, false)] // users method overrides
    public async Task SeedAsync_TestUsersMethodNotSpecified_TestThenTopLevelMethodThenDefaultUsed(SeedApplicationDatabaseMethod? usersMethod, SeedApplicationDatabaseMethod? testMethod, SeedApplicationDatabaseMethod? topLevelMethod, bool expectFull)
    {
        // arrange
        await SeedProcessDependencies(entityTypeNameChange: SystemEntityTypes.Process.Name);
        DbContext.People.Add(TestPeople.ForUser(TestUsers.User01Active, sequentialId: 1, namePrefix: "Predefined"));
        DbContext.Users.Add(TestUsers.User01Active); // existing data, so the fast method skips the table and the full method adds the others
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DbContext.ChangeTracker.Clear();
        var options = NewOptions(tablesEnabled: false);
        options.Value.Method = topLevelMethod;
        options.Value.Test!.Method = testMethod;
        options.Value.Test.Users!.Enabled = true;
        options.Value.Test.Users.Method = usersMethod;

        // act
        await NewSeeder(options).SeedAsync(TestContext.Current.CancellationToken);

        // assert
        (await DbContext.Users.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken)).Should().Be(expectFull ? TestUsersCount : 1);
    }

    [Fact]
    public async Task SeedAsync_EntityTypesAndLabelsDisabledWithFullMethod_NotSeeded()
    {
        // arrange
        const string changedName = "Changed";
        await SeedProcessDependencies(entityTypeNameChange: changedName); // only the system label, and one changed entity type
        var options = NewOptions(method: SeedApplicationDatabaseMethod.Full, tablesEnabled: false); // full would add the other labels and restore the name if run

        // act
        await NewSeeder(options).SeedAsync(TestContext.Current.CancellationToken);

        // assert
        (await DbContext.Labels.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
        (await DbContext.EntityTypes.SingleAsync(x => x.Id == SystemEntityTypes.Process.Id, TestContext.Current.CancellationToken)).Name.Should().Be(changedName);
        (await DbContext.Processes.WhereNotDeleted().SingleAsync(TestContext.Current.CancellationToken)).CompletedOn.Should().NotBeNull();
    }

    [Fact]
    public async Task SeedAsync_ExceptionOccursBeforeProcessDependenciesPersisted_ExceptionThrownAndNoProcessPersisted()
    {
        // arrange
        await FailInsertsInto(nameof(ApplicationDbContext.EntityTypes)); // the first table seeded
        var seeder = NewSeeder(NewOptions());
        var act = async () => await seeder.SeedAsync(TestContext.Current.CancellationToken);

        // act & assert
        await act.Should().ThrowAsync<DbUpdateException>();
        (await DbContext.Processes.WhereNotDeleted().AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task SeedAsync_ExceptionOccursAfterProcessPersisted_ExceptionThrownAndProcessFailedWithExceptionMessage()
    {
        // arrange
        await FailInsertsInto(nameof(ApplicationDbContext.Iso3166Countries)); // seeded after the process is persisted
        var seeder = NewSeeder(NewOptions());
        var act = async () => await seeder.SeedAsync(TestContext.Current.CancellationToken);

        // act & assert
        var exception = (await act.Should().ThrowAsync<DbUpdateException>()).Which;
        DbContext.ChangeTracker.Clear();
        var process = await DbContext.Processes.WhereNotDeleted().SingleAsync(TestContext.Current.CancellationToken);
        process.CompletedOn.Should().BeNull();
        process.FailedOn.Should().NotBeNull();
        process.Message.Should().Be(exception.Message);
        (await DbContext.EntityTypes.AnyAsync(TestContext.Current.CancellationToken)).Should().BeTrue(because: "the process refers to them");
        (await DbContext.Roles.WhereNotDeleted().AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse(because: "they were seeded before the error, and nothing of a failed seeding remains");
    }

    [Fact]
    public async Task SeedAsync_Stopped_ProcessFailedAndRestRolledBack()
    {
        // arrange
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var seeder = NewSeeder(NewOptions(), testDataSeeder: new StoppingTestDataSeeder(stopping));
        var act = async () => await seeder.SeedAsync(stopping.Token);

        // act & assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        DbContext.ChangeTracker.Clear();
        var process = await DbContext.Processes.WhereNotDeleted().SingleAsync(TestContext.Current.CancellationToken);
        process.CompletedOn.Should().BeNull();
        process.FailedOn.Should().NotBeNull();
        (await DbContext.Iso3166Countries.WhereNotDeleted().AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task SeedAsync_TestDataEnabledWithoutTestDataSeeder_ExceptionThrownAndProcessFailed()
    {
        // arrange
        var seeder = NewSeeder(NewOptions(), registerTestDataSeeder: false);
        var act = async () => await seeder.SeedAsync(TestContext.Current.CancellationToken);

        // act & assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage(ApplicationDatabaseSeeder.ExceptionMessageTestDataSeederNotRegistered);
        DbContext.ChangeTracker.Clear();
        var process = await DbContext.Processes.WhereNotDeleted().SingleAsync(TestContext.Current.CancellationToken);
        process.CompletedOn.Should().BeNull();
        process.FailedOn.Should().NotBeNull();
        (await DbContext.Users.IncludingDeletedUnchecked().AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task SeedAsync_TestDataDisabledWithoutTestDataSeeder_ReferenceDataSeededAndProcessCompleted()
    {
        // arrange
        var seeder = NewSeeder(NewOptions(testEnabled: false), registerTestDataSeeder: false);

        // act
        await seeder.SeedAsync(TestContext.Current.CancellationToken);

        // assert
        (await DbContext.Iso3166Countries.WhereNotDeleted().CountAsync(TestContext.Current.CancellationToken)).Should().Be(Iso3166CountriesCount);
        (await DbContext.Users.IncludingDeletedUnchecked().AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
        (await DbContext.Processes.WhereNotDeleted().SingleAsync(TestContext.Current.CancellationToken)).CompletedOn.Should().NotBeNull();
    }

    private ApplicationDatabaseSeeder NewSeeder(IOptions<SeedApplicationDatabaseOptions> options, bool registerTestDataSeeder = true, IApplicationDatabaseTestDataSeeder? testDataSeeder = null)
    {
        var timeProvider = TimeProvider.System;
        return new ApplicationDatabaseSeeder(
            administratorSeeder: new AdministratorSeeder(DbContext, NullLogger<AdministratorSeeder>.Instance, timeProvider),
            context: DbContext,
            entityTypesSeeder: new EntityTypesSeeder(DbContext, NullLogger<EntityTypesSeeder>.Instance),
            ianaTimeZonesSeeder: new IanaTimeZonesSeeder(DbContext, NullLogger<IanaTimeZonesSeeder>.Instance, timeProvider),
            iso3166CountriesSeeder: new Iso3166CountriesSeeder(DbContext, NullLogger<Iso3166CountriesSeeder>.Instance, timeProvider),
            labelsSeeder: new LabelsSeeder(DbContext, NullLogger<LabelsSeeder>.Instance, timeProvider),
            logger: NullLogger<ApplicationDatabaseSeeder>.Instance,
            rolesSeeder: new RolesSeeder(DbContext, NullLogger<RolesSeeder>.Instance, timeProvider),
            seedingOptions: options,
            timeProvider: timeProvider,
            testDataSeeder: registerTestDataSeeder ? testDataSeeder ?? new ApplicationDatabaseTestDataSeeder(NullLogger<ApplicationDatabaseTestDataSeeder>.Instance, new TestUsersSeeder(DbContext, NullLogger<TestUsersSeeder>.Instance)) : null);
    }

    private static IOptions<SeedApplicationDatabaseOptions> NewOptions(bool testEnabled = true, bool tablesEnabled = true, SeedApplicationDatabaseMethod method = SeedApplicationDatabaseMethod.Fast)
    {
        var options = new SeedApplicationDatabaseOptions
        {
            EntityTypes = new SeedApplicationDatabaseEntityTypesOptions { Enabled = tablesEnabled, Method = method },
            IanaTimeZones = new SeedApplicationDatabaseIanaTimeZonesOptions { Enabled = tablesEnabled, Method = method },
            Iso3166Countries = new SeedApplicationDatabaseIso3166CountriesOptions { Enabled = tablesEnabled, Method = method },
            Labels = new SeedApplicationDatabaseLabelsOptions { Enabled = tablesEnabled, Method = method },
            Test = new SeedApplicationDatabaseTestOptions
            {
                Enabled = testEnabled,
                Users = new ApplicationDatabaseSeedingTestUsersOptions { Count = TestUsersCount, Enabled = tablesEnabled, Method = method },
            },
        };
        return Options.Create(options);
    }

    // what must exist before the seeding process can be persisted (foreign keys): the entity types and the system label
    private async Task SeedProcessDependencies(string entityTypeNameChange)
    {
        var entityTypes = SystemEntityTypes.AllAsEntities().ToList();
        entityTypes.Single(x => x.Id == SystemEntityTypes.Process.Id).Name = entityTypeNameChange;
        DbContext.EntityTypes.AddRange(entityTypes);
        DbContext.Labels.Add(SystemLabels.System.ToEntity());
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DbContext.ChangeTracker.Clear();
    }

    // a real database failure at a chosen point of the seeding; tableName is always a nameof value (ddl can't be parameterized)
    private async Task FailInsertsInto(string tableName)
    {
        var sql = $"CREATE TRIGGER FailInserts{tableName} BEFORE INSERT ON {tableName} BEGIN SELECT RAISE(ABORT, 'inserts into {tableName} fail'); END;";
        await DbContext.Database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken);
    }

    // the signal to stop arrives while seeding
    private sealed class StoppingTestDataSeeder(CancellationTokenSource stopping) : IApplicationDatabaseTestDataSeeder
    {
        public async Task SeedAsync(SeedApplicationDatabaseTestOptions options, SeedApplicationDatabaseMethod defaultMethod, IReadOnlyMinimalEntity by, CancellationToken cancellationToken)
        {
            await stopping.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
        }
    }
}
