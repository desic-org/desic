using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.EntityTypes;
using Desic.Domain.IanaTimeZones;
using Desic.Domain.Iso3166Countries;
using Desic.Domain.Labels;
using Desic.Testing.Integration;
using Desic.Testing.Integration.Db;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Infrastructure.Data.SqlServer.Tests.Integration;

public class MigrationAndSeedingTests(SqlServerBasedOnConfig sqlServer)
{
    private readonly SqlServerBasedOnConfig _sqlServer = sqlServer;

    [Fact]
    public async Task UpdateAsync_EmptyDatabase_MigratesAndSeeds()
    {
        // arrange
        using var factory = new ApplicationDbContextFactory();
        await using var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer, contained: true);
        await database.InitializeAsync();
        var args = NewArgs(database);

        // act
        await Update(args);

        // assert
        var context = factory.CreateDbContext(args);
        (await context.EntityTypes.AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeTrue();
        (await context.IanaTimeZones.WhereNotDeleted().AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeTrue();
        (await context.Iso3166Countries.WhereNotDeleted().AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeTrue();
        (await context.Labels.WhereNotDeleted().AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeTrue();
        (await context.Users.WhereNotDeleted().AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeTrue();
    }

    [Fact]
    public async Task UpdateAsync_OnlySeedingInMigratedDatabase_Seeds()
    {
        // arrange
        using var factory = new ApplicationDbContextFactory();
        await using var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer, contained: true);
        await database.InitializeAsync();
        var args = NewArgs(database);
        var context = factory.CreateDbContext(args);
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken); // what dotnet ef database update does, so that never seeds
        (await context.EntityTypes.AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();

        // act
        await Update(args, migrate: false);

        // assert
        (await context.EntityTypes.AnyAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
        (await context.Users.WhereNotDeleted().AnyAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
    }

    [Fact]
    public async Task UpdateAsync_OnlySeedingInEmptyDatabase_ExceptionNamesMissingMigrations()
    {
        // arrange
        using var factory = new ApplicationDbContextFactory();
        await using var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer, contained: true);
        await database.InitializeAsync();
        var args = NewArgs(database);
        var context = factory.CreateDbContext(args);

        // act
        var act = () => Update(args, migrate: false);

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*lacks these migrations: {string.Join(", ", context.Database.GetMigrations())}");
        (await context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken)).Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateAsync_SeedingFailsAfterMigrating_OnlyFailedProcessRemainsAndNextRunSucceeds()
    {
        // arrange
        using var factory = new ApplicationDbContextFactory();
        await using var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer, contained: true);
        await database.InitializeAsync();
        var args = NewArgs(database);
        var context = factory.CreateDbContext(args);
        var update = () => Update([.. args, $"--{ApplicationDatabaseConfigKeys.SectionSeeding}:Administrator:Username", "incomplete"]); // the administrator is seeded last

        // act
        await update.Should().ThrowAsync<InvalidOperationException>();

        // assert
        (await context.EntityTypes.CountAsync(TestContext.Current.CancellationToken)).Should().Be(SystemEntityTypes.AllAsEntities().Count());
        (await context.Labels.WhereNotDeleted().CountAsync(TestContext.Current.CancellationToken)).Should().Be(SystemLabels.AllAsEntities().Count());
        var process = await context.Processes.WhereNotDeleted().SingleAsync(TestContext.Current.CancellationToken);
        process.FailedOn.Should().NotBeNull();
        process.CompletedOn.Should().BeNull();
        process.Message.Should().Contain("administrator is invalid");
        (await context.Roles.WhereNotDeleted().AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
        (await context.Iso3166Countries.WhereNotDeleted().AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
        (await context.Users.IncludingDeletedUnchecked().AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();

        // act
        await Update(args);

        // assert
        (await context.Processes.WhereNotDeleted().CountAsync(x => x.CompletedOn != null, TestContext.Current.CancellationToken)).Should().Be(1);
        (await context.Users.WhereNotDeleted().AnyAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
    }

    [Fact]
    public async Task UpdateAsync_SeveralSeedingsAtOnce_AllSucceedAndNothingIsAddedTwice()
    {
        // arrange
        const int count = 4;
        using var factory = new ApplicationDbContextFactory();
        await using var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer, contained: true);
        await database.InitializeAsync();
        var args = NewArgs(database);
        await Update(args, seed: false);

        // act
        await Task.WhenAll(Enumerable.Range(0, count).Select(_ => Task.Run(() => Update(args, migrate: false))));

        // assert
        var context = factory.CreateDbContext(args);
        (await context.Processes.WhereNotDeleted().CountAsync(x => x.CompletedOn != null, TestContext.Current.CancellationToken)).Should().Be(count);
        (await context.EntityTypes.CountAsync(TestContext.Current.CancellationToken)).Should().Be(SystemEntityTypes.AllAsEntities().Count());
        var countries = await context.Iso3166Countries.WhereNotDeleted().Select(x => x.Alpha2).ToListAsync(TestContext.Current.CancellationToken);
        countries.Should().NotBeEmpty().And.OnlyHaveUniqueItems();
        var roles = await context.Roles.WhereNotDeleted().Select(x => x.Name).ToListAsync(TestContext.Current.CancellationToken);
        roles.Should().NotBeEmpty().And.OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task UpdateAsync_MethodFullAgain_OnlyModifiesRecordsThatDiffer() // not in the tests of the seeders, because their database doesn't fill in the audit values
    {
        // arrange
        using var factory = new ApplicationDbContextFactory();
        await using var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer, contained: true);
        await database.InitializeAsync();
        var args = NewArgs(database);
        await Update(args);
        await using var context = factory.CreateDbContext(args);
        await context.Iso3166Countries.WhereNotDeleted().Where(x => x.Alpha2 == "nl").ExecuteUpdateAsync(x => x.SetProperty(y => y.Name, "Other"), TestContext.Current.CancellationToken);
        await context.IanaTimeZones.WhereNotDeleted().Where(x => x.Name == "America/New_York").ExecuteUpdateAsync(x => x.SetProperty(y => y.Comments, "Other"), TestContext.Current.CancellationToken);
        var countriesBefore = await GetCountries();
        var timeZonesBefore = await GetTimeZones();

        // act
        await Update([.. args, $"--{ApplicationDatabaseConfigKeys.SectionSeeding}:Method", "Full"]);

        // assert
        var countries = await GetCountries();
        var timeZones = await GetTimeZones();
        countries.Where(x => x.Alpha2 != "nl").Should().BeEquivalentTo(countriesBefore.Where(x => x.Alpha2 != "nl"));
        timeZones.Where(x => x.Name != "America/New_York").Should().BeEquivalentTo(timeZonesBefore.Where(x => x.Name != "America/New_York"));
        var country = countries.Single(x => x.Alpha2 == "nl");
        country.Name.Should().Be("Netherlands");
        country.ModifiedOn.Should().BeAfter(countriesBefore.Single(x => x.Alpha2 == "nl").ModifiedOn);
        var timeZone = timeZones.Single(x => x.Name == "America/New_York");
        timeZone.Comments.Should().Be("Eastern (most areas)");
        timeZone.ModifiedOn.Should().BeAfter(timeZonesBefore.Single(x => x.Name == "America/New_York").ModifiedOn);
        countries.Should().AllSatisfy(x => x.IsBeingSeeded.Should().BeFalse());
        timeZones.Should().AllSatisfy(x => x.IsBeingSeeded.Should().BeFalse());

        Task<List<Iso3166Country>> GetCountries() => context.Iso3166Countries.IncludingDeletedUnchecked().AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);
        Task<List<IanaTimeZone>> GetTimeZones() => context.IanaTimeZones.IncludingDeletedUnchecked().AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UpdateAsync_TimeZoneWithOtherCapitalsAndMethodFull_NewRecordAndOldOneSoftDeleted() // names are compared exactly, as with Sqlite
    {
        // arrange
        const string name = "Europe/Amsterdam";
        using var factory = new ApplicationDbContextFactory();
        await using var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer, contained: true);
        await database.InitializeAsync();
        var args = NewArgs(database);
        await Update(args);
        await using var context = factory.CreateDbContext(args);
        var id = await context.IanaTimeZones.WhereNotDeleted().Where(x => x.Name == name).Select(x => x.Id).SingleAsync(TestContext.Current.CancellationToken);
        await context.IanaTimeZones.WhereNotDeleted().Where(x => x.Id == id).ExecuteUpdateAsync(x => x.SetProperty(y => y.Name, "Europe/AMSTERDAM"), TestContext.Current.CancellationToken);

        // act
        await Update([.. args, $"--{ApplicationDatabaseConfigKeys.SectionSeeding}:IanaTimeZones:Method", "Full"]);

        // assert
        (await context.IanaTimeZones.WhereNotDeleted().Where(x => x.Name == name).Select(x => x.Id).SingleAsync(TestContext.Current.CancellationToken)).Should().NotBe(id);
        (await context.IanaTimeZones.IncludingDeletedUnchecked().Where(x => x.Id == id).Select(x => x.DeletedOn).SingleAsync(TestContext.Current.CancellationToken)).Should().NotBeNull();
    }

    [Fact]
    public async Task UpdateAsync_ManyTestUsersAndMethodFull_MissingOnesAdded() // with more than 2,100 parameters EF Core sends a list in another way, which fails for a column with its own collation
    {
        // arrange
        const int count = 1100; // each user is two parameters: the id and the username
        using var factory = new ApplicationDbContextFactory();
        await using var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer, contained: true);
        await database.InitializeAsync();
        var args = NewArgs(database);
        await Update(args);
        await using var context = factory.CreateDbContext(args);
        var countBefore = await context.Users.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken);
        const string section = $"{ApplicationDatabaseConfigKeys.SectionSeeding}:Test:Users";

        // act
        await Update([.. args, $"--{section}:Method", "Full", $"--{section}:Count", $"{count}"]);

        // assert
        countBefore.Should().BeInRange(1, count - 1);
        (await context.Users.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken)).Should().Be(count);
    }

    [Fact]
    public async Task SeedAsync_NewerVersionMigratedWhileWaiting_FailsAndRemovesNothing() // the updater looks before it waits for another seeding
    {
        // arrange
        const string newerMigration = "99990101000000_Newer";
        var newerId = Guid.CreateVersion7();
        using var factory = new ApplicationDbContextFactory();
        await using var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer, contained: true);
        await database.InitializeAsync();
        var args = NewArgs(database);
        await Update(args);
        var context = factory.CreateDbContext(args);
        await context.Database.ExecuteSqlAsync($"INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) VALUES ({newerMigration}, '99.0.0')", TestContext.Current.CancellationToken);
        context.EntityTypes.Add(new EntityType { Id = newerId, Key = "zzzz", Name = "Newer" });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        using var host = ApplicationDbContextFactory.CreateHostBuilder([.. args, $"--{ApplicationDatabaseConfigKeys.SectionSeeding}:Method", "Full"]).Build();
        await using var scope = host.Services.CreateAsyncScope();

        // act
        var act = () => scope.ServiceProvider.GetRequiredService<ApplicationDatabaseSeeder>().SeedAsync(TestContext.Current.CancellationToken);

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*{newerMigration}");
        (await context.EntityTypes.AnyAsync(x => x.Id == newerId, TestContext.Current.CancellationToken)).Should().BeTrue();
    }

    private static string[] NewArgs(IDatabase database) => ["--connection", database.GetConnectionString(), "--environment", Constants.TestEnvironmentName];

    // with services of its own each time, like a new run of the DbUpdater
    private static async Task Update(string[] args, bool migrate = true, bool seed = true)
    {
        using var host = ApplicationDbContextFactory.CreateHostBuilder(args).Build();
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDatabaseUpdater>().UpdateAsync(migrate: migrate, seed: seed, cancellationToken: TestContext.Current.CancellationToken);
    }
}
