using AwesomeAssertions;
using Desic.Domain.Labels;
using Desic.Domain.Roles;
using Desic.Domain.SystemStatuses;
using Desic.Infrastructure.Data;
using Desic.Testing.Integration.Db;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Desic.Infrastructure.Tools.DbUpdater.Tests.Integration;

public class DbUpdaterTests(SqlServerBasedOnConfig sqlServer)
{
    private const string MigrationsEnabledKey = "--Databases:Application:Migrations:Enabled";
    private readonly SqlServerBasedOnConfig _sqlServer = sqlServer;

    [Fact]
    public async Task Run_SqliteAndRepeated_MigratesAndSeedsDatabase()
    {
        // arrange
        await using var database = new EmptyDatabaseSqlite();
        await database.InitializeAsync();
        string[] args = ["-p", "Sqlite", "-c", database.GetConnectionString()];

        // act
        var first = await DbUpdaterProcess.Run(args);
        var second = await DbUpdaterProcess.Run(args); // already up to date

        // assert
        first.ExitCode.Should().Be(0, because: first.Output);
        second.ExitCode.Should().Be(0, because: second.Output);
        using var factory = new Data.Sqlite.ApplicationDbContextFactory();
        var context = factory.CreateDbContext(["--connection", database.GetConnectionString()]);
        await AssertMigratedAndSeeded(context);
        first.Output.Should().Contain($"Applying migration '{context.Database.GetMigrations().First()}'");
    }

    [Fact]
    public async Task Run_ReferenceDataMissing_IsAddedToExistingDatabase()
    {
        // arrange
        const string alpha2 = "nl";
        await using var database = new EmptyDatabaseSqlite();
        await database.InitializeAsync();
        string[] args = ["-p", "Sqlite", "-c", database.GetConnectionString()];
        var first = await DbUpdaterProcess.Run(args);
        first.ExitCode.Should().Be(0, because: first.Output);
        using var factory = new Data.Sqlite.ApplicationDbContextFactory();
        var context = factory.CreateDbContext(["--connection", database.GetConnectionString()]);
        await context.Labels.Where(x => x.Id == SystemLabels.System.Id).ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        await context.IanaTimeZones.Where(x => x.Name == "Europe/Amsterdam").ExecuteDeleteAsync(TestContext.Current.CancellationToken); // refers to the country
        (await context.Iso3166Countries.Where(x => x.Alpha2 == alpha2).ExecuteDeleteAsync(TestContext.Current.CancellationToken)).Should().Be(1);

        // act
        var second = await DbUpdaterProcess.Run(args);

        // assert
        second.ExitCode.Should().Be(0, because: second.Output);
        (await context.Labels.AnyAsync(x => x.Id == SystemLabels.System.Id, TestContext.Current.CancellationToken)).Should().BeTrue();
        var country = await context.Iso3166Countries.SingleAsync(x => x.Alpha2 == alpha2, TestContext.Current.CancellationToken);
        (await context.IanaTimeZones.AnyAsync(x => x.CountryId == country.Id, TestContext.Current.CancellationToken)).Should().BeTrue();
    }

    [Fact]
    public async Task Run_DatabaseIsNewer_SucceedsWithWarningAndChangesNothing()
    {
        // arrange
        const string newerMigration = "99990101000000_Newer";
        await using var database = new EmptyDatabaseSqlite();
        await database.InitializeAsync();
        string[] args = ["-p", "Sqlite", "-c", database.GetConnectionString()];
        var first = await DbUpdaterProcess.Run(args);
        first.ExitCode.Should().Be(0, because: first.Output);
        using var factory = new Data.Sqlite.ApplicationDbContextFactory();
        var context = factory.CreateDbContext(["--connection", database.GetConnectionString()]);
        await context.Database.ExecuteSqlAsync($"INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) VALUES ({newerMigration}, '99.0.0')", TestContext.Current.CancellationToken);
        await context.Labels.ExecuteDeleteAsync(TestContext.Current.CancellationToken);

        // act
        var (exitCode, output) = await DbUpdaterProcess.Run(args);

        // assert
        exitCode.Should().Be(0, because: output);
        output.Should().Contain("warn:").And.Contain($"newer than this version, which doesn't have these migrations: {newerMigration}");
        await AssertNotSeededAgain(context);
    }

    [Fact]
    public async Task Run_DatabaseHasOtherMigrations_FailsAndChangesNothing() // e.g. a local database after the first migration was created again
    {
        // arrange
        const string otherMigration = "20200101000000_Initial";
        await using var database = new EmptyDatabaseSqlite();
        await database.InitializeAsync();
        string[] args = ["-p", "Sqlite", "-c", database.GetConnectionString()];
        var first = await DbUpdaterProcess.Run(args);
        first.ExitCode.Should().Be(0, because: first.Output);
        using var factory = new Data.Sqlite.ApplicationDbContextFactory();
        var context = factory.CreateDbContext(["--connection", database.GetConnectionString()]);
        var migration = context.Database.GetMigrations().First();
        await context.Database.ExecuteSqlAsync($"UPDATE __EFMigrationsHistory SET MigrationId = {otherMigration} WHERE MigrationId = {migration}", TestContext.Current.CancellationToken);
        await context.Labels.ExecuteDeleteAsync(TestContext.Current.CancellationToken);

        // act
        var (exitCode, output) = await DbUpdaterProcess.Run(args);

        // assert
        exitCode.Should().Be(1);
        output.Should().Contain("fail:").And.Contain($"({otherMigration})").And.Contain($"({migration})");
        await AssertNotSeededAgain(context);
    }

    [Fact]
    public async Task Run_AdministratorConfigured_AdministratorAddedOnce()
    {
        // arrange
        const string configKey = "--Databases:Application:Seeding:Administrator";
        await using var database = new EmptyDatabaseSqlite();
        await database.InitializeAsync();
        string[] args = ["-p", "Sqlite", "-c", database.GetConnectionString(), $"{configKey}:Issuer", "https://issuer.test/", $"{configKey}:Subject", "subject", $"{configKey}:Username", "first-admin"];

        // act
        var first = await DbUpdaterProcess.Run(args);
        var second = await DbUpdaterProcess.Run(args);

        // assert
        first.ExitCode.Should().Be(0, because: first.Output);
        second.ExitCode.Should().Be(0, because: second.Output);
        using var factory = new Data.Sqlite.ApplicationDbContextFactory();
        var context = factory.CreateDbContext(["--connection", database.GetConnectionString()]);
        var user = await context.Users.SingleAsync(TestContext.Current.CancellationToken);
        user.Username.Should().Be("first-admin");
        var userRole = await context.UserRoles.SingleAsync(TestContext.Current.CancellationToken);
        (userRole.UserId, userRole.RoleId).Should().Be((user.Id, SystemRoles.Administrator.Id));
    }

    [Fact]
    public async Task Run_SystemDownInDatabaseAndConfiguration_StillSeedsAndSystemStaysDown() // it is for maintenance, which is when this tool runs
    {
        // arrange
        await using var database = new EmptyDatabaseSqlite();
        await database.InitializeAsync();
        string[] args = ["-p", "Sqlite", "-c", database.GetConnectionString(), "--SystemStatus:Mode", "Down"];
        var first = await DbUpdaterProcess.Run(args);
        first.ExitCode.Should().Be(0, because: first.Output);
        using var factory = new Data.Sqlite.ApplicationDbContextFactory();
        var context = factory.CreateDbContext(["--connection", database.GetConnectionString()]);
        context.SystemStatuses.Add(new SystemStatus { Id = SystemStatus.SingleId, Mode = SystemMode.Down });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await context.Labels.ExecuteDeleteAsync(TestContext.Current.CancellationToken);

        // act
        var second = await DbUpdaterProcess.Run(args);

        // assert
        second.ExitCode.Should().Be(0, because: second.Output);
        (await context.Labels.AnyAsync(x => x.Id == SystemLabels.System.Id, TestContext.Current.CancellationToken)).Should().BeTrue();
        (await context.SystemStatuses.SingleAsync(TestContext.Current.CancellationToken)).Mode.Should().Be(SystemMode.Down);
    }

    [Fact]
    public async Task Run_SqliteAfterSeedingFailed_Succeeds() // also shows whether EF Core still needs ReleaseMigrationsLockAsync, see the README of Infrastructure.Data.Sqlite
    {
        // arrange
        await using var database = new EmptyDatabaseSqlite();
        await database.InitializeAsync();
        string[] args = ["-p", "Sqlite", "-c", database.GetConnectionString()];
        string[] argsIncompleteAdministrator = [.. args, "--Databases:Application:Seeding:Administrator:Username", "first-admin"];

        // act
        var first = await DbUpdaterProcess.Run(args); // the lock only remained in a database without pending migrations
        var failed = await DbUpdaterProcess.Run(argsIncompleteAdministrator);
        var last = await DbUpdaterProcess.Run(args);

        // assert
        first.ExitCode.Should().Be(0, because: first.Output);
        failed.ExitCode.Should().NotBe(0);
        failed.Output.Should().Contain("Administrator", because: "the original error is reported");
        last.ExitCode.Should().Be(0, because: last.Output);
    }

    [Fact]
    public async Task Run_SqlServerAndRepeated_InitializesMigratesAndSeedsDatabase()
    {
        // arrange
        const string apiPassword = "IntegrationTesting!1";
        await using var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer);
        await database.InitializeAsync();
        var connectionStringMaster = new SqlConnectionStringBuilder(database.GetConnectionString()) { InitialCatalog = "master" }.ConnectionString;
        await DropDatabase(connectionStringMaster, database.DatabaseName); // the tool should create it
        // the migrations and api users are created by the tool and then used to connect
        var connectionString = new SqlConnectionStringBuilder(database.GetConnectionString()) { IntegratedSecurity = false, UserID = string.Empty, Password = string.Empty }.ConnectionString;
        string[] args =
        [
            "-p", "SqlServer",
            "-ci", connectionStringMaster,
            "--ConnectionStrings:SqlServer", connectionString,
            "--Databases:Application:SqlServer:Initialization:Name", database.DatabaseName,
            "--Databases:Application:SqlServer:Api:ConnectionBehavior:Password", apiPassword,
            "--Databases:Application:SqlServer:Migrations:ConnectionBehavior:Password", "IntegrationTesting!2",
        ];

        // act
        var first = await DbUpdaterProcess.Run(args);
        var second = await DbUpdaterProcess.Run(args); // already up to date

        // assert
        first.ExitCode.Should().Be(0, because: first.Output);
        second.ExitCode.Should().Be(0, because: second.Output);
        var connectionStringApi = new SqlConnectionStringBuilder(connectionString) { UserID = "api", Password = apiPassword }.ConnectionString;
        using var factory = new Data.SqlServer.ApplicationDbContextFactory();
        await AssertMigratedAndSeeded(factory.CreateDbContext(["--connection", connectionStringApi]));
    }

    [Fact]
    public async Task Run_UnsupportedProvider_Fails()
    {
        // act
        var (exitCode, output) = await DbUpdaterProcess.Run("-p", "Unsupported", "-c", "unused");

        // assert
        exitCode.Should().NotBe(0);
        output.Should().Contain("Unsupported database provider: Unsupported");
    }

    [Fact]
    public async Task Run_NothingEnabled_Fails()
    {
        // act
        var (exitCode, output) = await DbUpdaterProcess.Run("-p", "Sqlite", "-c", "Data Source=:memory:", MigrationsEnabledKey, "false");

        // assert
        exitCode.Should().Be(1);
        output.Should().Contain("No initialization or migrations occurred because they are not enabled");
    }

    [Fact]
    public async Task Run_MigrationFails_Fails()
    {
        // arrange
        var databaseFilePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}", "desic.db"); // the directory does not exist

        // act
        var (exitCode, output) = await DbUpdaterProcess.Run("-p", "Sqlite", "-c", $"Data Source={databaseFilePath}");

        // assert
        exitCode.Should().NotBe(0);
        output.Should().Contain("unable to open database file");
    }

    // after a run that seeded, and then removing the labels
    private static async Task AssertNotSeededAgain(ApplicationDbContext context)
    {
        (await context.Labels.AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
        (await context.Processes.CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
    }

    private static async Task AssertMigratedAndSeeded(ApplicationDbContext context)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        (await context.EntityTypes.AnyAsync(cancellationToken)).Should().BeTrue();
        (await context.IanaTimeZones.AnyAsync(x => x.CountryId != null, cancellationToken)).Should().BeTrue();
        (await context.Iso3166Countries.AnyAsync(cancellationToken)).Should().BeTrue();
        (await context.Labels.AnyAsync(cancellationToken)).Should().BeTrue();
        (await context.Users.IgnoreQueryFilters().AnyAsync(cancellationToken)).Should().BeFalse(because: "test data should not be seeded by default");
    }

    private static async Task DropDatabase(string connectionStringMaster, string databaseName)
    {
        using var connection = new SqlConnection(connectionStringMaster);
        await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}];";
        await command.ExecuteNonQueryAsync();
    }
}
