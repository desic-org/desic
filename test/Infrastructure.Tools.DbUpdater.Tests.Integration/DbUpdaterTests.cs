using AwesomeAssertions;
using Desic.Domain.Labels;
using Desic.Domain.Roles;
using Desic.Domain.SystemStatuses;
using Desic.Infrastructure.Data;
using Desic.Testing.Integration.Db;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace Desic.Infrastructure.Tools.DbUpdater.Tests.Integration;

public class DbUpdaterTests(SqlServerBasedOnConfig sqlServer)
{
    private const string MigrationsEnabledKey = "--Databases:Application:Migrations:Enabled";
    private const string SeedingEnabledKey = "--Databases:Application:Seeding:Enabled";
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
    public async Task Run_SqliteAfterSeedingFailed_Succeeds()
    {
        // arrange
        await using var database = new EmptyDatabaseSqlite();
        await database.InitializeAsync();
        string[] args = ["-p", "Sqlite", "-c", database.GetConnectionString()];
        string[] argsIncompleteAdministrator = [.. args, "--Databases:Application:Seeding:Administrator:Username", "first-admin"];

        // act
        var first = await DbUpdaterProcess.Run(args);
        var failed = await DbUpdaterProcess.Run(argsIncompleteAdministrator);
        var last = await DbUpdaterProcess.Run(args);

        // assert
        first.ExitCode.Should().Be(0, because: first.Output);
        failed.ExitCode.Should().Be(1);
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
        var connectionString = new SqlConnectionStringBuilder(database.GetConnectionString()) { IntegratedSecurity = false, UserID = "migrations", Password = string.Empty }.ConnectionString;
        string[] args =
        [
            "-p", "SqlServer",
            "-ci", connectionStringMaster,
            "--ConnectionStrings:SqlServer", connectionString,
            "--Databases:Application:SqlServer:Api:Password", apiPassword,
            "--Databases:Application:SqlServer:Migrations:Password", "IntegrationTesting!2",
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
    public async Task Run_NothingEnabled_Fails()
    {
        // act
        var (exitCode, output) = await DbUpdaterProcess.Run("-p", "Sqlite", "-c", "Data Source=:memory:", MigrationsEnabledKey, "false", SeedingEnabledKey, "false");

        // assert
        exitCode.Should().Be(1);
        output.Should().Contain("Nothing to do");
    }

    [Fact]
    public async Task Run_OnlyConnectionOfMigrationsAsArgument_AdministratorOfSettingsIgnored() // it can be the one of another server
    {
        // act
        var (exitCode, output) = await DbUpdaterProcess.Run("-p", "SqlServer", "-c", "Server=one;Database=Desic;User ID=migrations;Password=password", "--ConnectionStrings:SqlServerInitialization", "Server=two;User ID=sa;Password=password", MigrationsEnabledKey, "false", SeedingEnabledKey, "false");

        // assert
        exitCode.Should().Be(1);
        output.Should().Contain("Initialize: False").And.Contain("Nothing to do");
    }

    [Fact]
    public async Task Run_MigratingAndSeedingSeparately_EachDoesOnlyItsPart()
    {
        // arrange
        await using var database = new EmptyDatabaseSqlite();
        await database.InitializeAsync();
        string[] args = ["-p", "Sqlite", "-c", database.GetConnectionString()];
        using var factory = new Data.Sqlite.ApplicationDbContextFactory();
        var context = factory.CreateDbContext(["--connection", database.GetConnectionString()]);

        // act
        var seededTooEarly = await DbUpdaterProcess.Run([.. args, MigrationsEnabledKey, "false"]);
        var migrated = await DbUpdaterProcess.Run([.. args, SeedingEnabledKey, "false"]);
        var seededByMigrating = await context.Labels.AnyAsync(TestContext.Current.CancellationToken);
        var seeded = await DbUpdaterProcess.Run([.. args, MigrationsEnabledKey, "false"]);

        // assert
        seededTooEarly.ExitCode.Should().Be(1);
        seededTooEarly.Output.Should().Contain($"lacks these migrations: {context.Database.GetMigrations().First()}");
        migrated.ExitCode.Should().Be(0, because: migrated.Output);
        seededByMigrating.Should().BeFalse();
        seeded.ExitCode.Should().Be(0, because: seeded.Output);
        await AssertMigratedAndSeeded(context);
    }

    [Theory]
    [InlineData("Unsupported database provider: Unsupported", "-p", "Unsupported", "-c", "unused")] // before there is a host
    [InlineData("The connection string ConnectionStrings:SqlServer is missing", "-p", "SqlServer")]
    [InlineData("--connection-init is only for SqlServer", "-p", "Sqlite", "-c", "Data Source=:memory:", "-ci", "Server=one")]
    [InlineData("has no Database", "-p", "SqlServer", "-c", "Server=one;User ID=migrations;Password=password")]
    [InlineData("--connection has no password, and the setting Databases:Application:SqlServer:Migrations:Password is missing", "-p", "SqlServer", "-c", "Server=one;Database=Desic;User ID=migrations")]
    [InlineData("different servers: two and one", "-p", "SqlServer", "-c", "Server=one;Database=Desic;User ID=migrations;Password=password", "-ci", "Server=two;User ID=sa;Password=password")]
    [InlineData("different servers: two and one", "-p", "SqlServer", "--ConnectionStrings:SqlServer", "Server=one;Database=Desic;User ID=migrations;Password=password", "--ConnectionStrings:SqlServerInitialization", "Server=two;User ID=sa;Password=password")]
    [InlineData("SystemStatus", "-p", "Sqlite", "-c", "Data Source=:memory:", "--SystemStatus:Mode", "Unknown")] // when the host starts
    [InlineData("unable to open database file", "-p", "Sqlite", "-c", "Data Source=/does/not/exist/desic.db")] // while updating
    public async Task Run_Error_FailsAndLogsItOnce(string message, params string[] args)
    {
        // act
        var (exitCode, output) = await DbUpdaterProcess.Run(args);

        // assert
        exitCode.Should().Be(1);
        output.Should().Contain(message);
        Regex.Count(output, "^(fail|crit): (Desic|Microsoft.Extensions.Hosting)", RegexOptions.Multiline).Should().Be(1, because: output);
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
