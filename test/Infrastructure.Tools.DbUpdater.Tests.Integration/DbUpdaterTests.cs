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
        await AssertMigratedAndSeeded(factory.CreateDbContext(["--connection", database.GetConnectionString()]));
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
