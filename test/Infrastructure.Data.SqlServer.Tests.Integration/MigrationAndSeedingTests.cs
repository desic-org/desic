using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Testing.Integration;
using Desic.Testing.Integration.Db;
using Microsoft.EntityFrameworkCore;

namespace Desic.Infrastructure.Data.SqlServer.Tests.Integration;

public class MigrationAndSeedingTests(SqlServerBasedOnConfig sqlServer)
{
    private readonly SqlServerBasedOnConfig _sqlServer = sqlServer;

    [Fact]
    public async Task MigrateAsync_FromApplicationDbContextFactory_MigratesAndSeedsDatabase()
    {
        // arrange
        using var factory = new ApplicationDbContextFactory();
        await using var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer, contained: true);
        await database.InitializeAsync();
        var context = factory.CreateDbContext(["--connection", database.GetConnectionString(), "--environment", Constants.TestEnvironmentName]);

        // act
        await context.Database.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        // assert
        (await context.EntityTypes.AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeTrue();
        (await context.IanaTimeZones.AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeTrue();
        (await context.Iso3166Countries.AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeTrue();
        (await context.Labels.AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeTrue();
        (await context.Users.AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeTrue();
    }

    [Fact]
    public async Task MigrateAsync_TimeZoneWithOtherCapitalsAndMethodFull_NewRecordAndOldOneSoftDeleted() // names are compared exactly, as with Sqlite
    {
        // arrange
        const string name = "Europe/Amsterdam";
        using var factory = new ApplicationDbContextFactory();
        await using var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer, contained: true);
        await database.InitializeAsync();
        string[] args = ["--connection", database.GetConnectionString(), "--environment", Constants.TestEnvironmentName];
        await using var contextBefore = factory.CreateDbContext(args);
        await contextBefore.Database.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);
        var id = await contextBefore.IanaTimeZones.Where(x => x.Name == name).Select(x => x.Id).SingleAsync(TestContext.Current.CancellationToken);
        await contextBefore.IanaTimeZones.Where(x => x.Id == id).ExecuteUpdateAsync(x => x.SetProperty(y => y.Name, "Europe/AMSTERDAM"), TestContext.Current.CancellationToken);
        await using var context = factory.CreateDbContext([.. args, $"--{ApplicationDatabaseConfigKeys.SectionSeeding}:IanaTimeZones:Method", "Full"]);

        // act
        await context.Database.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        // assert
        (await context.IanaTimeZones.Where(x => x.Name == name).Select(x => x.Id).SingleAsync(TestContext.Current.CancellationToken)).Should().NotBe(id);
        (await context.IanaTimeZones.IgnoreSoftDeleteFilter().Where(x => x.Id == id).Select(x => x.DeletedOn).SingleAsync(TestContext.Current.CancellationToken)).Should().NotBeNull();
    }

    [Fact]
    public async Task MigrateAsync_ManyTestUsersAndMethodFull_MissingOnesAdded() // with more than 2,100 parameters EF Core sends a list in another way, which fails for a column with its own collation
    {
        // arrange
        const int count = 1100; // each user is two parameters: the id and the username
        using var factory = new ApplicationDbContextFactory();
        await using var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer, contained: true);
        await database.InitializeAsync();
        string[] args = ["--connection", database.GetConnectionString(), "--environment", Constants.TestEnvironmentName];
        await using var contextBefore = factory.CreateDbContext(args);
        await contextBefore.Database.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);
        var countBefore = await contextBefore.Users.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken);
        const string section = $"{ApplicationDatabaseConfigKeys.SectionSeeding}:Test:Users";
        await using var context = factory.CreateDbContext([.. args, $"--{section}:Method", "Full", $"--{section}:Count", $"{count}"]);

        // act
        await context.Database.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        // assert
        countBefore.Should().BeInRange(1, count - 1);
        (await context.Users.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken)).Should().Be(count);
    }

    [Fact]
    public async Task MigrateAsync_FromApplicationDbContextFactoryWithSeedingDisabled_MigratesAndDoesNotSeedDatabase()
    {
        // arrange
        using var factory = new ApplicationDbContextFactory();
        await using var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer, contained: true);
        await database.InitializeAsync();
        var context = factory.CreateDbContext(["--connection", database.GetConnectionString(), "--environment", Constants.TestEnvironmentName, $"--{ApplicationDatabaseConfigKeys.SeedingEnabled}", $"{false}"]);

        // act
        await context.Database.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        // assert
        (await context.EntityTypes.AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeFalse();
        (await context.IanaTimeZones.AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeFalse();
        (await context.Iso3166Countries.AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeFalse();
        (await context.Labels.AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeFalse();
        (await context.Users.AnyAsync(cancellationToken: TestContext.Current.CancellationToken)).Should().BeFalse();
    }
}
