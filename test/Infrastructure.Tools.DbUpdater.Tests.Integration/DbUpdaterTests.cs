using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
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
        await context.Labels.WhereNotDeleted().Where(x => x.Id == SystemLabels.System.Id).ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        await context.IanaTimeZones.WhereNotDeleted().Where(x => x.Name == "Europe/Amsterdam").ExecuteDeleteAsync(TestContext.Current.CancellationToken); // refers to the country
        (await context.Iso3166Countries.WhereNotDeleted().Where(x => x.Alpha2 == alpha2).ExecuteDeleteAsync(TestContext.Current.CancellationToken)).Should().Be(1);

        // act
        var second = await DbUpdaterProcess.Run(args);

        // assert
        second.ExitCode.Should().Be(0, because: second.Output);
        (await context.Labels.WhereNotDeleted().AnyAsync(x => x.Id == SystemLabels.System.Id, TestContext.Current.CancellationToken)).Should().BeTrue();
        var country = await context.Iso3166Countries.WhereNotDeleted().SingleAsync(x => x.Alpha2 == alpha2, TestContext.Current.CancellationToken);
        (await context.IanaTimeZones.WhereNotDeleted().AnyAsync(x => x.CountryId == country.Id, TestContext.Current.CancellationToken)).Should().BeTrue();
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
        await context.Labels.WhereNotDeleted().ExecuteDeleteAsync(TestContext.Current.CancellationToken);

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
        await context.Labels.WhereNotDeleted().ExecuteDeleteAsync(TestContext.Current.CancellationToken);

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
        var user = await context.Users.WhereNotDeleted().SingleAsync(TestContext.Current.CancellationToken);
        user.Username.Should().Be("first-admin");
        var userRole = await context.UserRoles.WhereNotDeleted().SingleAsync(TestContext.Current.CancellationToken);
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
        await context.Labels.WhereNotDeleted().ExecuteDeleteAsync(TestContext.Current.CancellationToken);

        // act
        var second = await DbUpdaterProcess.Run(args);

        // assert
        second.ExitCode.Should().Be(0, because: second.Output);
        (await context.Labels.WhereNotDeleted().AnyAsync(x => x.Id == SystemLabels.System.Id, TestContext.Current.CancellationToken)).Should().BeTrue();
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

    [Theory]
    [InlineData(DbProviders.Sqlite)]
    [InlineData(DbProviders.SqlServer)]
    public async Task Run_TargetMigration0_UndoesEverythingAndNextRunStartsAgain(string dbProvider)
    {
        // arrange
        await using var database = await NewDatabase(dbProvider);
        var first = await DbUpdaterProcess.Run(database.Args);
        var context = database.NewContext();
        var migrations = context.Database.GetMigrations().ToList();

        // act
        var nothing = await DbUpdaterProcess.Run([.. database.Args, "-t", migrations[^1]]);
        var undone = await DbUpdaterProcess.Run([.. database.Args, "-t", "0"]);
        var applied = await context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
        var notApplied = await DbUpdaterProcess.Run([.. database.Args, "--target-migration", migrations[^1]]);
        var appliedAfterwards = await context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
        var last = await DbUpdaterProcess.Run(database.Args);

        // assert
        first.ExitCode.Should().Be(0, because: first.Output);
        nothing.ExitCode.Should().Be(0, because: nothing.Output);
        nothing.Output.Should().Contain("Nothing to undo").And.NotContain("Undoing");
        undone.ExitCode.Should().Be(0, because: undone.Output);
        undone.Output.Should().Contain("warn:").And.Contain($"Undoing these migrations, which deletes everything that was saved in their tables and columns: {string.Join(", ", migrations.AsEnumerable().Reverse())}");
        undone.Output.Should().NotContain("The api has access").And.NotContain("Applying migration");
        applied.Should().BeEmpty();
        notApplied.ExitCode.Should().Be(1);
        notApplied.Output.Should().Contain("Nothing was changed, because the database lacks these migrations").And.Contain(migrations[^1]);
        appliedAfterwards.Should().BeEmpty();
        last.ExitCode.Should().Be(0, because: last.Output);
        await AssertMigratedAndSeeded(database.NewContextOfApi());
    }

    [Theory]
    [InlineData(DbProviders.Sqlite)]
    [InlineData(DbProviders.SqlServer)]
    public async Task Run_WrongTargetMigration_FailsAndNextRunSucceeds(string dbProvider)
    {
        // arrange
        const string newerMigration = "99990101000000_Newer";
        await using var database = await NewDatabase(dbProvider);
        var first = await DbUpdaterProcess.Run(database.Args);
        var context = database.NewContext();

        // act
        var wrongName = await DbUpdaterProcess.Run([.. database.Args, "-t", "Typo"]);
        var next = await DbUpdaterProcess.Run(database.Args);
        await context.Database.ExecuteSqlAsync($"INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) VALUES ({newerMigration}, '99.0.0')", TestContext.Current.CancellationToken);
        var newer = await DbUpdaterProcess.Run([.. database.Args, "-t", "0"]);

        // assert
        first.ExitCode.Should().Be(0, because: first.Output);
        wrongName.ExitCode.Should().Be(1);
        wrongName.Output.Should().Contain("Nothing was changed, because this version has no migration 'Typo'");
        next.ExitCode.Should().Be(0, because: next.Output);
        newer.ExitCode.Should().Be(1);
        newer.Output.Should().Contain("Nothing was changed, because the database has migrations that this version doesn't have").And.Contain(newerMigration);
        await AssertMigratedAndSeeded(context);
    }

    [Theory]
    [InlineData(DbProviders.Sqlite)]
    [InlineData(DbProviders.SqlServer)]
    public async Task Run_TargetMigrationAsEnvironmentVariable_UndoesNothing(string dbProvider) // one that stays behind would undo the next migration
    {
        // arrange
        await using var database = await NewDatabase(dbProvider);
        var first = await DbUpdaterProcess.Run(database.Args);
        var environment = new Dictionary<string, string> { ["target-migration"] = "0", ["DOTNET_target-migration"] = "0", ["TargetMigration"] = "0", ["t"] = "0" };

        // act
        var second = await DbUpdaterProcess.Run(environment, database.Args);

        // assert
        first.ExitCode.Should().Be(0, because: first.Output);
        second.ExitCode.Should().Be(0, because: second.Output);
        second.Output.Should().Contain("migrate: True").And.NotContain("Undoing");
        var context = database.NewContext();
        await AssertMigratedAndSeeded(context);
        (await context.Processes.WhereNotDeleted().CountAsync(TestContext.Current.CancellationToken)).Should().Be(2);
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
        var seededByMigrating = await context.Labels.WhereNotDeleted().AnyAsync(TestContext.Current.CancellationToken);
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
    [InlineData("Argument 5 has no value", "-p", "Sqlite", "-c", "Data Source=:memory:", "-t")] // this one and the next ones were ignored, and then a normal run would start
    [InlineData("--target-migration needs", "-p", "Sqlite", "-c", "Data Source=:memory:", "-t", "")]
    [InlineData("--target-migration needs", "-p", "Sqlite", "-c", "Data Source=:memory:", "--Target-Migration=")]
    [InlineData("Argument 5 is not known", "-p", "Sqlite", "-c", "Data Source=:memory:", "-target-migration", "0")]
    [InlineData("Argument 5 is not known", "-p", "Sqlite", "-c", "Data Source=:memory:", "--target-migratoin", "0")]
    [InlineData("Argument 5 is not known", "-p", "Sqlite", "-c", "Data Source=:memory:", "0")]
    [InlineData("Argument 2 is not known", "--provider=Sqlite", "--target=0", "-c", "Data Source=:memory:")]
    [InlineData("the database doesn't exist", "-p", "Sqlite", "-c", "Data Source=/does/not/exist/desic.db", "-t", "0")]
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

    private async Task<TestDatabase> NewDatabase(string dbProvider)
    {
        if (dbProvider == DbProviders.Sqlite)
        {
            var sqlite = new EmptyDatabaseSqlite();
            await sqlite.InitializeAsync();
            return new(sqlite, ["-p", dbProvider, "-c", sqlite.GetConnectionString()], sqlite.GetConnectionString(), sqlite.GetConnectionString());
        }

        const string password = "IntegrationTesting!1";
        var database = new EmptyDatabaseSqlServerBasedOnConfig(_sqlServer, contained: true); // otherwise its users would belong to the server, which all tests share
        await database.InitializeAsync();
        string NewConnectionString(string userId) => new SqlConnectionStringBuilder(database.GetConnectionString()) { IntegratedSecurity = false, UserID = userId, Password = password }.ConnectionString;
        string[] args = ["-p", dbProvider, "-ci", database.GetConnectionString(), "-c", NewConnectionString("migrations"), "--Databases:Application:SqlServer:Api:Password", password];
        return new(database, args, NewConnectionString("migrations"), NewConnectionString("api"));
    }

    private sealed class TestDatabase(IDatabase database, string[] args, string connectionString, string connectionStringApi) : IAsyncDisposable
    {
        private readonly IDatabase _database = database;
        private readonly string _connectionString = connectionString;
        private readonly string _connectionStringApi = connectionStringApi;
        private readonly List<IDisposable> _factories = []; // these also dispose their contexts

        public string[] Args { get; } = args;

        public ApplicationDbContext NewContext() => NewContext(_connectionString);
        public ApplicationDbContext NewContextOfApi() => NewContext(_connectionStringApi);

        public ValueTask DisposeAsync()
        {
            foreach (var factory in _factories) factory.Dispose();
            return _database.DisposeAsync();
        }

        private ApplicationDbContext NewContext(string connectionString)
        {
            string[] contextArgs = ["--connection", connectionString];
            if (_database is EmptyDatabaseSqlite)
            {
                var sqlite = new Data.Sqlite.ApplicationDbContextFactory();
                _factories.Add(sqlite);
                return sqlite.CreateDbContext(contextArgs);
            }
            var sqlServer = new Data.SqlServer.ApplicationDbContextFactory();
            _factories.Add(sqlServer);
            return sqlServer.CreateDbContext(contextArgs);
        }
    }

    [Fact]
    public async Task Run_PasswordWithoutQuotes_IsNotInError() // the part after a space is an argument of its own
    {
        // act
        var (exitCode, output) = await DbUpdaterProcess.Run("-p", "SqlServer", "--Databases:Application:SqlServer:Migrations:Password", "first", "--secret");

        // assert
        exitCode.Should().Be(1);
        output.Should().Contain("Argument 5 is not known").And.NotContain("secret");
    }

    // after a run that seeded, and then removing the labels
    private static async Task AssertNotSeededAgain(ApplicationDbContext context)
    {
        (await context.Labels.WhereNotDeleted().AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
        (await context.Processes.WhereNotDeleted().CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
    }

    private static async Task AssertMigratedAndSeeded(ApplicationDbContext context)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        (await context.EntityTypes.AnyAsync(cancellationToken)).Should().BeTrue();
        (await context.IanaTimeZones.WhereNotDeleted().AnyAsync(x => x.CountryId != null, cancellationToken)).Should().BeTrue();
        (await context.Iso3166Countries.WhereNotDeleted().AnyAsync(cancellationToken)).Should().BeTrue();
        (await context.Labels.WhereNotDeleted().AnyAsync(cancellationToken)).Should().BeTrue();
        (await context.Users.IncludingDeletedUnchecked().AnyAsync(cancellationToken)).Should().BeFalse(because: "test data should not be seeded by default");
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
