using AwesomeAssertions;
using Desic.Testing.Integration.Db;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;

namespace Desic.Infrastructure.Data.SqlServer.Tests.Integration;

// every name has a ] and every password has characters with a meaning in a statement or a connection string
public class InitializationTests(SqlServerBasedOnConfig sqlServer)
{
    private const string Password1 = "It's]a;Test=1";
    private const string Password2 = "An'other]Test;2";
    private readonly SqlServerBasedOnConfig _sqlServer = sqlServer;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAsync_NewDatabase_EachUserHasExactlyItsRights(bool contained)
    {
        // arrange
        await using var database = await NewDatabase(contained);

        // act
        await database.Update();

        // assert
        (await database.AsAdministrator("SELECT CONVERT(int, containment) FROM sys.databases WHERE name = DB_NAME()")).Should().Be(contained ? 1 : 0);
        foreach (var (schema, permission, expected) in new[] { ("app", "SELECT", 1), ("app", "INSERT", 1), ("app", "UPDATE", 1), ("app", "DELETE", 1), ("app", "ALTER", 0), ("app", "CONTROL", 0), ("ref", "SELECT", 1), ("ref", "INSERT", 0), ("ref", "UPDATE", 0), ("ref", "DELETE", 0), ("ref", "ALTER", 0), ("ref", "CONTROL", 0) })
        {
            (await database.AsApi($"SELECT HAS_PERMS_BY_NAME('{schema}', 'SCHEMA', '{permission}')")).Should().Be(expected, because: $"{permission} on {schema}");
        }
        (await database.AsApi("SELECT STRING_AGG(permission_name, ',') WITHIN GROUP (ORDER BY permission_name) FROM fn_my_permissions(NULL, 'DATABASE') WHERE permission_name NOT LIKE 'VIEW ANY COLUMN%'")).Should().Be("CONNECT");
        (await database.AsApi("SELECT STRING_AGG(name, ',') FROM sys.database_principals WHERE type = 'R' AND name <> 'public' AND IS_ROLEMEMBER(name) = 1")).Should().Be("rl_api");
        await AssertRefused(() => database.AsApi("CREATE TABLE app.Test (Id int)"));
        await AssertRefused(() => database.AsApi("DELETE FROM ref.Iso3166Countries"));
        await AssertRefused(() => database.AsApi("SELECT COUNT(*) FROM dbo.__EFMigrationsHistory"));
        await database.AsApi("DELETE FROM app.Labels");

        await database.AsMigrations("CREATE TABLE app.Test (Id int); DROP TABLE app.Test;");
        (await database.AsMigrations("SELECT IS_ROLEMEMBER('db_owner')")).Should().Be(1);
        foreach (var asUser in new[] { database.AsApi, database.AsMigrations })
        {
            (await asUser("SELECT COUNT(*) FROM fn_my_permissions(NULL, 'SERVER') WHERE permission_name NOT IN ('CONNECT SQL', 'VIEW ANY DATABASE')")).Should().Be(0);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAsync_Repeated_RepairsPermissionsAndKeepsOpenConnections(bool contained)
    {
        // arrange
        await using var database = await NewDatabase(contained);
        await database.Update();
        await database.AsMigrations("REVOKE SELECT ON SCHEMA::[ref] TO [rl_api]; DENY DELETE ON SCHEMA::[app] TO [rl_api];");
        await using var connection = new SqlConnection(database.ConnectionStringApi);
        await connection.OpenAsync(TestContext.Current.CancellationToken);

        // act
        var log = await database.Update();

        // assert
        (await Execute(connection, "SELECT HAS_PERMS_BY_NAME('ref', 'SCHEMA', 'SELECT') + HAS_PERMS_BY_NAME('app', 'SCHEMA', 'DELETE')")).Should().Be(2);
        log.Should().NotContain("created").And.NotContain("changed");

        // with nothing to repair it changes nothing, not even to the same value, because that can refuse a working api when it signs in
        await database.AsAdministrator("CREATE TRIGGER NoChanges ON DATABASE FOR DDL_DATABASE_SECURITY_EVENTS AS THROW 50001, 'Something was changed', 1;");
        await database.Update();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAsync_AfterRunThatStoppedAfterInitializing_Finishes(bool contained)
    {
        // arrange
        await using var database = await NewDatabase(contained);
        await database.Update(migrate: false);
        (await database.AsMigrations("SELECT COUNT(*) FROM sys.tables")).Should().Be(0);

        // act
        await database.Update();

        // assert
        (await database.AsApi("SELECT COUNT(*) FROM app.Labels")).Should().Be(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAsync_OtherPasswordsWithAdministrator_AreChanged(bool contained)
    {
        // arrange
        await using var database = await NewDatabase(contained);
        await database.Update();
        var (api, migrations) = (database.ConnectionStringApi, database.ConnectionStringMigrations);
        (database.PasswordApi, database.PasswordMigrations) = (Password2, Password1);

        // act
        var log = await database.Update();

        // assert
        await database.AsApi("SELECT 1");
        await database.AsMigrations("SELECT 1");
        await AssertCannotSignIn(api);
        await AssertCannotSignIn(migrations);
        log.Contains("It belongs to the whole server", StringComparison.Ordinal).Should().Be(!contained);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAsync_OtherPasswordOfApiWithoutAdministrator_IsOnlyChangedWhenContained(bool contained)
    {
        // arrange
        await using var database = await NewDatabase(contained);
        await database.Update();
        database.PasswordApi = Password2;

        // act
        var act = () => database.Update(administrator: false);

        // assert
        if (contained)
        {
            await act.Should().NotThrowAsync();
            await database.AsApi("SELECT 1");
        }
        else
        {
            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*of the api can't sign in*ConnectionStrings:SqlServerInitialization*");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAsync_WithoutAdministrator_NeedsDatabaseAndUserOfMigrations(bool contained)
    {
        // arrange
        await using var database = await NewDatabase(contained);

        // act
        var start = Stopwatch.GetTimestamp();
        var missingDatabase = () => database.Update(administrator: false);
        await missingDatabase.Should().ThrowAsync<InvalidOperationException>().WithMessage("The user of the migrations can't sign in*or the user or the database doesn't exist*ConnectionStrings:SqlServerInitialization*");
        Stopwatch.GetElapsedTime(start).Should().BeLessThan(TimeSpan.FromSeconds(30), because: "EF Core only reports this after a minute");
        (await database.AsAdministrator($"SELECT COUNT(*) FROM sys.databases WHERE name = N'{database.Name}'", "master")).Should().Be(0);
        await database.Update();
        database.PasswordMigrations = Password1;
        var wrongPassword = () => database.Update(administrator: false);
        await wrongPassword.Should().ThrowAsync<InvalidOperationException>().WithMessage("The user of the migrations can't sign in*its password is wrong*");
        database.PasswordMigrations = Password2;

        // assert
        await database.Update(administrator: false);
        await database.AsApi("SELECT 1");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAsync_WithoutPasswordOfApi_NeedsItsUser(bool contained)
    {
        // arrange
        await using var database = await NewDatabase(contained);
        database.PasswordApi = null;

        // act
        var missingUser = () => database.Update();
        await missingUser.Should().ThrowAsync<InvalidOperationException>().WithMessage("*of the api doesn't exist*Databases:Application:SqlServer:Api:Password*");
        database.PasswordApi = Password1;
        await database.Update();
        await database.AsMigrations($"ALTER ROLE [rl_api] DROP MEMBER {Quote(database.Api)}");
        database.PasswordApi = null;
        var log = await database.Update();

        // assert
        log.Should().Contain("Not checked whether");
        database.PasswordApi = Password1;
        await database.AsApi("SELECT COUNT(*) FROM app.Labels");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAsync_AdministratorForEverything_KeepsItsRightsAndGetsNoUser(bool contained)
    {
        // arrange
        await using var database = await NewDatabase(contained);
        database.MigrationsAsAdministrator = true;

        // act
        await database.Update();
        await database.Update();

        // assert
        (await database.AsAdministrator("SELECT IS_SRVROLEMEMBER('sysadmin')")).Should().Be(1);
        (await database.AsAdministrator("SELECT USER_NAME()")).Should().Be("dbo");
        (await database.AsAdministrator("SELECT COUNT(*) FROM sys.database_principals WHERE name IN ('sa', SUSER_SNAME())")).Should().Be(0);
        await database.AsApi("SELECT COUNT(*) FROM app.Labels");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAsync_UserIsAnotherAdministratorOfServer_IsNeverChanged(bool contained)
    {
        // arrange
        await using var database = await NewDatabase(contained);
        await database.AsAdministrator($"CREATE LOGIN {Quote(database.Api)} WITH PASSWORD = N'{Password1.Replace("'", "''")}'; ALTER SERVER ROLE [sysadmin] ADD MEMBER {Quote(database.Api)};", "master");
        await database.AsAdministrator($"CREATE LOGIN {Quote(database.Migrations)} WITH PASSWORD = N'{Password2.Replace("'", "''")}'; ALTER SERVER ROLE [sysadmin] ADD MEMBER {Quote(database.Migrations)};", "master");
        var (api, migrations) = (database.ConnectionStringApi, database.ConnectionStringMigrations);
        (database.PasswordApi, database.PasswordMigrations) = (Password2, Password1);

        // act
        var updateApi = () => database.Update();
        await updateApi.Should().ThrowAsync<InvalidOperationException>().WithMessage("The api can't use an administrator of the server*Databases:Application:SqlServer:Api:UserId*");
        await database.AsAdministrator($"DROP LOGIN {Quote(database.Api)}", "master");
        var updateMigrations = () => database.Update();
        await updateMigrations.Should().ThrowAsync<InvalidOperationException>().WithMessage("The user of the migrations can't sign in*");

        // assert
        (await Execute(migrations, "SELECT USER_NAME()")).Should().Be("dbo", because: "it still has its password and its rights");
        await AssertCannotSignIn(api);
        database.PasswordMigrations = Password2;
        await database.Update();
        (await Execute(migrations, "SELECT USER_NAME()")).Should().Be("dbo");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAsync_ApiHasUserOfMigrations_FailsBeforeAnythingChanges(bool contained)
    {
        // arrange
        await using var database = await NewDatabase(contained);
        database.Api = database.Migrations.ToUpperInvariant();

        // act
        var act = () => database.Update();

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("The api can't use the same user as the migrations*");
        (await database.AsAdministrator($"SELECT COUNT(*) FROM sys.databases WHERE name = N'{database.Name}'", "master")).Should().Be(0);
    }

    [Fact]
    public async Task UpdateAsync_AdministratorWithRightsInDatabaseOnly_IsEnough() // the closest that a local test comes to Azure
    {
        // arrange
        const string administrator = "administrator_of_database";
        await using var database = await NewDatabase(contained: true);
        await database.Create();
        await database.AsAdministrator($"CREATE USER [{administrator}] WITH PASSWORD = N'{Password1.Replace("'", "''")}'; ALTER ROLE [db_owner] ADD MEMBER [{administrator}];");
        database.ConnectionStringAdministrator = database.ConnectionString(administrator, Password1);

        // act
        await database.Update();
        await database.Update();

        // assert
        await database.AsMigrations("CREATE TABLE app.Test (Id int)");
        await database.AsApi("SELECT COUNT(*) FROM app.Labels");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAsync_SeveralAtOnceInExistingDatabase_AllSucceed(bool contained)
    {
        // arrange
        await using var database = await NewDatabase(contained);
        await database.Create();

        // act
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => database.Update(migrate: false))));
        await database.Update();
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => database.Update())));

        // assert
        await database.AsApi("SELECT COUNT(*) FROM app.Labels");
        await database.AsMigrations("SELECT 1");
    }

    [Fact]
    public async Task UpdateAsync_UsersWithoutTheirLogins_AreConnectedAgain() // e.g. after restoring a backup of another server
    {
        // arrange
        await using var database = await NewDatabase(contained: false);
        await database.Update();
        await database.AsAdministrator($"ALTER DATABASE {Quote(database.Name)} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; ALTER DATABASE {Quote(database.Name)} SET MULTI_USER;", "master"); // a login that is still signed in can't be dropped
        foreach (var name in new[] { database.Api, database.Migrations }) await database.AsAdministrator($"DROP LOGIN {Quote(name)}", "master");

        // act
        await database.Update();

        // assert
        await database.AsApi("SELECT COUNT(*) FROM app.Labels");
        await database.AsMigrations("CREATE TABLE app.Test (Id int)");
    }

    [Fact]
    public async Task UpdateAsync_LoginOfMigrationsOwnsDatabase_Succeeds() // e.g. when it created the database itself; it can't get a user then
    {
        // arrange
        await using var database = await NewDatabase(contained: false);
        await database.Update();
        await database.AsAdministrator($"DROP USER {Quote(database.Migrations)}; ALTER AUTHORIZATION ON DATABASE::{Quote(database.Name)} TO {Quote(database.Migrations)};");
        database.PasswordMigrations = "Other]'; password 3";

        // act
        await database.Update();

        // assert
        (await database.AsMigrations("SELECT USER_NAME()")).Should().Be("dbo");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpdateAsync_ApiHasMoreRights_KeepsThemWithWarning(bool contained)
    {
        // arrange
        await using var database = await NewDatabase(contained);
        var first = await database.Update();
        await database.AsAdministrator($"ALTER ROLE [db_datareader] ADD MEMBER {Quote(database.Api)}; GRANT CREATE TABLE TO {Quote(database.Api)};");

        // act
        var second = await database.Update();

        // assert
        first.Should().NotContain("more rights");
        second.Should().Contain("has more rights than it needs, and keeps them: db_datareader, CREATE TABLE");
        (await database.AsApi("SELECT IS_ROLEMEMBER('db_datareader')")).Should().Be(1);
    }

    [Fact]
    public async Task UpdateAsync_DatabaseExistsButCannotBeOpened_FailsAndCreatesNothing()
    {
        // arrange
        await using var database = await NewDatabase(contained: true);
        await database.AsAdministrator($"CREATE DATABASE {Quote(database.Name)}; ALTER DATABASE {Quote(database.Name)} SET OFFLINE;", "master");

        // act
        var act = () => database.Update();

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*exists, but the administrator can't open it");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateAsync_PasswordTooWeak_FailsWithoutPasswordInErrorAndSucceedsLater(bool contained)
    {
        // arrange
        await using var database = await NewDatabase(contained);
        database.PasswordApi = "weak-'];";

        // act
        var act = () => database.Update(); // also checks that no log and error has a password
        await act.Should().ThrowAsync<SqlException>().WithMessage("*Password validation failed*");
        database.PasswordApi = Password1;
        await database.Update();

        // assert
        await database.AsApi("SELECT 1");
    }

    private async Task<TestDatabase> NewDatabase(bool contained) => new(await _sqlServer.GetConnectionString(), contained);

    private static async Task AssertCannotSignIn(string connectionString)
    {
        var act = () => Execute(connectionString, "SELECT 1");
        (await act.Should().ThrowAsync<SqlException>()).Which.Number.Should().Be(18456);
    }

    private static async Task AssertRefused(Func<Task> act) => (await act.Should().ThrowAsync<SqlException>()).Which.Number.Should().BeOneOf(229, 262, 2760);

    private static async Task<object?> Execute(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(new SqlConnectionStringBuilder(connectionString) { ConnectRetryCount = 0, Pooling = false }.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        return await Execute(connection, sql);
    }

    private static async Task<object?> Execute(SqlConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
    }

    private static string Quote(string name) => $"[{name.Replace("]", "]]")}]";

    // a database that doesn't exist yet, with users of its own, because the server is shared with other tests
    private sealed class TestDatabase(string connectionStringServer, bool contained) : IAsyncDisposable
    {
        private readonly string _connectionStringServer = connectionStringServer;
        private readonly string _id = Guid.CreateVersion7().ToString("N", CultureInfo.InvariantCulture);
        private readonly bool _contained = contained;

        public string Api { get; set; } = $"api]{Guid.CreateVersion7():N}";
        public string Migrations { get; } = $"migrations]{Guid.CreateVersion7():N}";
        public string Name => $"desic]{_id}";
        public string? PasswordApi { get; set; } = Password1;
        public string PasswordMigrations { get; set; } = Password2;
        public bool MigrationsAsAdministrator { get; set; }
        public string ConnectionStringAdministrator { get; set; } = connectionStringServer;
        public string ConnectionStringApi => ConnectionString(Api, PasswordApi!);
        public string ConnectionStringMigrations => MigrationsAsAdministrator ? new SqlConnectionStringBuilder(_connectionStringServer) { InitialCatalog = Name }.ConnectionString : ConnectionString(Migrations, PasswordMigrations);

        public string ConnectionString(string userId, string password) => new SqlConnectionStringBuilder(_connectionStringServer) { InitialCatalog = Name, IntegratedSecurity = false, Password = password, Pooling = false, UserID = userId }.ConnectionString;

        public Task<object?> AsAdministrator(string sql) => AsAdministrator(sql, Name);
        public Task<object?> AsAdministrator(string sql, string database) => Execute(new SqlConnectionStringBuilder(_connectionStringServer) { InitialCatalog = database }.ConnectionString, sql);
        public Task<object?> AsApi(string sql) => Execute(ConnectionStringApi, sql);
        public Task<object?> AsMigrations(string sql) => Execute(ConnectionStringMigrations, sql);

        // an empty one, without any of the users
        public async Task Create()
        {
            if (_contained) await AsAdministrator("IF EXISTS (SELECT 1 FROM sys.configurations WHERE name = 'contained database authentication' AND value_in_use = 0) BEGIN EXEC sp_configure 'contained database authentication', 1; RECONFIGURE; END", "master");
            await AsAdministrator($"CREATE DATABASE {Quote(Name)} CONTAINMENT = {(_contained ? "PARTIAL" : "NONE")}", "master");
        }

        // one run of the DbUpdater without seeding, returns what it logged; also checks that no log or error has a password
        public async Task<string> Update(bool administrator = true, bool migrate = true)
        {
            var log = new ConcurrentQueue<string>();
            string[] passwords = [.. new[] { Password1, Password2, PasswordApi, PasswordMigrations, new SqlConnectionStringBuilder(_connectionStringServer).Password }.OfType<string>().Where(x => x.Length > 0)];
            var builder = ApplicationDbContextFactory.CreateHostBuilder(
            [
                "--Databases:Application:SqlServer:Api:Password", PasswordApi ?? string.Empty,
                "--Databases:Application:SqlServer:Api:UserId", Api,
                "--Databases:Application:SqlServer:Initialization:Contained", $"{_contained}",
                "--Logging:LogLevel:Microsoft.EntityFrameworkCore", "Trace", // the settings file only has the warnings, and a password could also be in the rest
            ]);
            builder.Logging.ClearProviders().SetMinimumLevel(LogLevel.Trace).AddProvider(new LogProvider(log));
            builder.Services.AddSqlServerInfrastructure(builder.Configuration, ConnectionStringMigrations, administrator ? ConnectionStringAdministrator : null);
            using var host = builder.Build();
            await using var scope = host.Services.CreateAsyncScope();
            try
            {
                await scope.ServiceProvider.GetRequiredService<ApplicationDatabaseUpdater>().UpdateAsync(migrate: migrate, seed: false, TestContext.Current.CancellationToken);
            }
            catch (Exception ex)
            {
                passwords.Should().AllSatisfy(x => ex.ToString().Should().NotContain(x));
                throw;
            }
            finally
            {
                passwords.Should().AllSatisfy(x => string.Join('\n', log).Should().NotContain(x));
            }
            if (migrate) log.Should().Contain(x => x.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
            return string.Join('\n', log.Where(x => x.StartsWith(typeof(ApplicationDatabaseInitializer).FullName!, StringComparison.Ordinal)));
        }

        public async ValueTask DisposeAsync()
        {
            await AsAdministrator($"IF DB_ID(N'{Name}') IS NOT NULL BEGIN IF DATABASEPROPERTYEX(N'{Name}', 'Status') = 'OFFLINE' ALTER DATABASE {Quote(Name)} SET ONLINE; ALTER DATABASE {Quote(Name)} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE {Quote(Name)}; END", "master");
            foreach (var name in new[] { Api, Migrations }) await AsAdministrator($"IF SUSER_ID(N'{name}') IS NOT NULL DROP LOGIN {Quote(name)}", "master");
        }
    }

    private sealed class LogProvider(ConcurrentQueue<string> log) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new Logger(categoryName, log);
        public void Dispose() { }

        private sealed class Logger(string category, ConcurrentQueue<string> log) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => log.Enqueue($"{category}: {formatter(state, exception)} {exception}");
        }
    }
}
