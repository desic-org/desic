using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Text;
using ConfigKeys = Desic.Infrastructure.Data.Providers.ApplicationDatabaseConfigKeys.SqlServer;

namespace Desic.Infrastructure.Data.SqlServer;

// contained database: its users have their own password; otherwise each user belongs to a login of the server with the same name, which only the administrator can create or change
// no password may be in a log or an error, and every name and password in a statement goes through Name or Text
public sealed class ApplicationDatabaseInitializer(ILogger<ApplicationDatabaseInitializer> logger, InitializeApplicationDatabaseOptions options) : IApplicationDatabaseInitializer
{
    private const int EngineEditionAzureSqlDatabase = 5;
    private const int ErrorDatabaseNotOpened = 4060;
    private const int ErrorLoginFailed = 18456;
    private const string RoleApi = "rl_api";

    // other roles of a user, and permissions of its own; with a collation, because in a contained database these two have different ones
    private const string ExtraRightsSql = $"""
        SELECT STRING_AGG(CONVERT(nvarchar(max), rights.name), ', ') FROM (
            SELECT USER_NAME(role_principal_id) COLLATE DATABASE_DEFAULT AS name FROM sys.database_role_members WHERE member_principal_id = DATABASE_PRINCIPAL_ID(@value) AND role_principal_id <> DATABASE_PRINCIPAL_ID('{RoleApi}')
            UNION ALL
            SELECT permission_name COLLATE DATABASE_DEFAULT FROM sys.database_permissions WHERE grantee_principal_id = DATABASE_PRINCIPAL_ID(@value) AND permission_name <> 'CONNECT' AND state <> 'D'
        ) AS rights
        """;

    // what the api may do; new permissions reach every database with the next run, but one that is only removed here stays, so also add a REVOKE
    private static readonly (string Schema, string[] Permissions)[] _apiPermissions =
    [
        (ApplicationDbContext.AppSchema, ["SELECT", "INSERT", "UPDATE", "DELETE"]),
        (ApplicationDbContext.RefSchema, ["SELECT"]),
    ];

    private readonly SqlConnectionStringBuilder? _administrator = options.ConnectionStringInitialization == null ? null : new(options.ConnectionStringInitialization);
    private readonly string? _apiPassword = options.ApiPassword;
    private readonly string _apiUserId = options.ApiUserId;
    private readonly bool _containedWhenCreated = options.Contained;
    private readonly ILogger<ApplicationDatabaseInitializer> _logger = logger;
    private readonly SqlConnectionStringBuilder _migrations = new(options.ConnectionStringMigrations);

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (IsUserOf(_migrations, _apiUserId) || (_administrator != null && IsUserOf(_administrator, _apiUserId)))
        {
            throw new InvalidOperationException($"The api can't use the same user as the migrations or the administrator: '{_apiUserId}' ({ConfigKeys.UserIdApi})");
        }

        if (_administrator != null) await InitializeAsAdministratorAsync(_administrator, cancellationToken);

        try
        {
            // EF Core needs a minute to report that this fails
            await using var connection = await OpenAsync(_migrations, _migrations.InitialCatalog, cancellationToken);
        }
        catch (SqlException ex) when (ex.Number is ErrorLoginFailed or ErrorDatabaseNotOpened) // the server doesn't always say which of these it is
        {
            var advice = _administrator == null ? $" Run it with {ConfigKeys.ConnectionStringInitialization} to create or repair them." : string.Empty;
            throw new InvalidOperationException($"The user of the migrations can't sign in to the database '{_migrations.InitialCatalog}': its password is wrong, or the user or the database doesn't exist.{advice}", ex);
        }
    }

    public async Task GrantAccessAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(_migrations, _migrations.InitialCatalog, cancellationToken);
        await LockAsync(connection, cancellationToken);
        await CheckApiIsNotServerAdministratorAsync(connection, cancellationToken);

        var contained = await IsContainedAsync(connection, cancellationToken);
        var userExists = await UserExistsAsync(connection, _apiUserId, cancellationToken);
        if (!userExists && (!contained || _apiPassword == null))
        {
            throw new InvalidOperationException($"The user '{_apiUserId}' of the api doesn't exist, and can only be created with {ConfigKeys.PasswordApi}{(contained ? string.Empty : $" and {ConfigKeys.ConnectionStringInitialization}, because the database isn't contained")}");
        }
        // only when it is different, because changing it stops the open connections of the api
        var changePassword = userExists && contained && _apiPassword != null && !await CanSignInAsync(_apiUserId, _apiPassword, _migrations.InitialCatalog, cancellationToken);

        // all or nothing; never sign in as the api before the commit, because that waits for this transaction
        await using (var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken))
        {
            await ExecuteAsync(connection, GetRoleSql(), cancellationToken, transaction);
            if (!userExists) await ExecuteAsync(connection, $"CREATE USER {Name(_apiUserId)} WITH PASSWORD = {Text(_apiPassword!)}, DEFAULT_SCHEMA = [{ApplicationDbContext.AppSchema}];", cancellationToken, transaction);
            if (changePassword) await ExecuteAsync(connection, $"ALTER USER {Name(_apiUserId)} WITH PASSWORD = {Text(_apiPassword!)};", cancellationToken, transaction);
            await ExecuteAsync(connection, GetMemberSql(RoleApi, _apiUserId), cancellationToken, transaction);
            await transaction.CommitAsync(cancellationToken);
        }
        if (!userExists) _logger.LogInformation("User created: {UserName}", _apiUserId);
        if (changePassword) _logger.LogInformation("Password changed of user: {UserName}", _apiUserId);

        if (_apiPassword == null)
        {
            _logger.LogWarning("Not checked whether {UserName} can sign in, because {Setting} is missing", _apiUserId, ConfigKeys.PasswordApi);
        }
        else if (!await CanSignInAsync(_apiUserId, _apiPassword, _migrations.InitialCatalog, cancellationToken))
        {
            throw new InvalidOperationException($"The user '{_apiUserId}' of the api can't sign in with the password of {ConfigKeys.PasswordApi}.{(contained ? string.Empty : $" Only a run with {ConfigKeys.ConnectionStringInitialization} can change it, because the database isn't contained.")}");
        }
        if (await ScalarAsync(connection, ExtraRightsSql, cancellationToken, _apiUserId) is string rights)
        {
            _logger.LogWarning("The user {UserName} of the api has more rights than it needs, and keeps them: {Rights}", _apiUserId, rights);
        }
        _logger.LogInformation("The api has access to the database as: {UserName}", _apiUserId);
    }

    private async Task InitializeAsAdministratorAsync(SqlConnectionStringBuilder administrator, CancellationToken cancellationToken)
    {
        await using var connection = await OpenOrCreateDatabaseAsync(administrator, cancellationToken);
        await LockAsync(connection, cancellationToken);
        await CheckApiIsNotServerAdministratorAsync(connection, cancellationToken);

        var contained = await IsContainedAsync(connection, cancellationToken);
        if (contained) await EnableContainedUsersAsync(connection, cancellationToken);

        // an administrator would lose its rights in the database by getting a user there, and never gets another password
        var name = _migrations.UserID;
        if (SignsInWithPassword(_migrations) && !IsUserOf(administrator, name) && !await IsServerAdministratorAsync(connection, name, cancellationToken))
        {
            if (contained) await CreateOrChangeUserAsync(connection, name, _migrations.Password, cancellationToken);
            else await CreateOrChangeLoginAsync(connection, name, _migrations.Password, cancellationToken);

            // the login that owns the database already has all rights there, as dbo, and can't get another user
            var isOwner = !contained && await ScalarAsync(connection, "SELECT 1 FROM sys.database_principals WHERE name = 'dbo' AND sid = SUSER_SID(@value)", cancellationToken, name) != null;
            if (!contained && !isOwner) await CreateOrConnectUserAsync(connection, name, defaultSchema: null, cancellationToken);
            if (!isOwner) await ExecuteAsync(connection, GetMemberSql("db_owner", name), cancellationToken);
        }

        if (!contained && _apiPassword != null)
        {
            await CreateOrChangeLoginAsync(connection, _apiUserId, _apiPassword, cancellationToken);
            await CreateOrConnectUserAsync(connection, _apiUserId, defaultSchema: ApplicationDbContext.AppSchema, cancellationToken);
        }
    }

    #region Database
    private async Task<SqlConnection> OpenOrCreateDatabaseAsync(SqlConnectionStringBuilder administrator, CancellationToken cancellationToken)
    {
        var name = _migrations.InitialCatalog;
        try
        {
            return await OpenAsync(administrator, name, cancellationToken);
        }
        catch (SqlException ex) when (ex.Number == ErrorDatabaseNotOpened)
        {
            // it probably doesn't exist, see below
        }

        var connection = await OpenAsync(administrator, "master", cancellationToken);
        try
        {
            // not with DB_ID, because in Azure that only knows the current database
            if (await ScalarAsync(connection, "SELECT database_id FROM sys.databases WHERE name = @value", cancellationToken, name) != null) throw new InvalidOperationException($"The database '{name}' exists, but the administrator can't open it");
            if (await IsAzureSqlDatabaseAsync(connection, cancellationToken)) throw new InvalidOperationException($"The database '{name}' doesn't exist. Create it in Azure first: this tool doesn't, because that costs money and needs choices");
            if (_containedWhenCreated) await EnableContainedUsersAsync(connection, cancellationToken);
            await ExecuteAsync(connection, $"CREATE DATABASE {Name(name)} CONTAINMENT = {(_containedWhenCreated ? "PARTIAL" : "NONE")};", cancellationToken);
            _logger.LogInformation("Database created: {DatabaseName}, contained: {Contained}", name, _containedWhenCreated);
            await connection.ChangeDatabaseAsync(name, cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private async Task EnableContainedUsersAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        if (await IsAzureSqlDatabaseAsync(connection, cancellationToken)) return; // always possible there
        if (await ScalarAsync(connection, "SELECT CONVERT(int, value_in_use) FROM sys.configurations WHERE name = 'contained database authentication'", cancellationToken) is 1) return;
        await ExecuteAsync(connection, "EXEC sp_configure 'contained database authentication', 1; RECONFIGURE;", cancellationToken);
        _logger.LogInformation("Contained database authentication enabled for the server");
    }

    private static async Task<bool> IsAzureSqlDatabaseAsync(SqlConnection connection, CancellationToken cancellationToken)
        => await ScalarAsync(connection, "SELECT CONVERT(int, SERVERPROPERTY('EngineEdition'))", cancellationToken) is EngineEditionAzureSqlDatabase;

    private static async Task<bool> IsContainedAsync(SqlConnection connection, CancellationToken cancellationToken)
        => await IsAzureSqlDatabaseAsync(connection, cancellationToken) // not contained according to its sys.databases, but its users can have a password
        || await ScalarAsync(connection, "SELECT CONVERT(int, containment) FROM sys.databases WHERE name = DB_NAME()", cancellationToken) is 1;
    #endregion

    #region Users
    private async Task CreateOrChangeUserAsync(SqlConnection connection, string name, string password, CancellationToken cancellationToken)
    {
        if (!await UserExistsAsync(connection, name, cancellationToken))
        {
            await ExecuteAsync(connection, $"CREATE USER {Name(name)} WITH PASSWORD = {Text(password)};", cancellationToken);
            _logger.LogInformation("User created: {UserName}", name);
        }
        else if (!await CanSignInAsync(name, password, _migrations.InitialCatalog, cancellationToken))
        {
            await ExecuteAsync(connection, $"ALTER USER {Name(name)} WITH PASSWORD = {Text(password)};", cancellationToken);
            _logger.LogInformation("Password changed of user: {UserName}", name);
        }
    }

    private async Task CreateOrChangeLoginAsync(SqlConnection connection, string name, string password, CancellationToken cancellationToken)
    {
        if (await ScalarAsync(connection, "SELECT SUSER_ID(@value)", cancellationToken, name) == null)
        {
            await ExecuteAsync(connection, $"CREATE LOGIN {Name(name)} WITH PASSWORD = {Text(password)};", cancellationToken);
            _logger.LogInformation("Login created: {UserName}", name);
        }
        else if (!await CanSignInAsync(name, password, "master", cancellationToken))
        {
            await ExecuteAsync(connection, $"ALTER LOGIN {Name(name)} WITH PASSWORD = {Text(password)};", cancellationToken);
            _logger.LogWarning("Password changed of login: {UserName}. It belongs to the whole server, so every other database with this user needs the new password too", name);
        }
    }

    private async Task CreateOrConnectUserAsync(SqlConnection connection, string name, string? defaultSchema, CancellationToken cancellationToken)
    {
        if (!await UserExistsAsync(connection, name, cancellationToken))
        {
            await ExecuteAsync(connection, $"CREATE USER {Name(name)} FOR LOGIN {Name(name)}{(defaultSchema == null ? string.Empty : $" WITH DEFAULT_SCHEMA = {Name(defaultSchema)}")};", cancellationToken);
            _logger.LogInformation("User created: {UserName}", name);
        }
        else
        {
            // connects a user to its login again, e.g. after restoring a backup of another server
            await ExecuteAsync(connection, $"IF (SELECT sid FROM sys.database_principals WHERE name = {Text(name)}) <> SUSER_SID({Text(name)}) ALTER USER {Name(name)} WITH LOGIN = {Name(name)};", cancellationToken);
        }
    }

    // these two only change what is different: even repeating a permission makes the api wait, and can refuse it when it signs in at that moment
    private static string GetRoleSql()
    {
        var sql = new StringBuilder($"IF DATABASE_PRINCIPAL_ID('{RoleApi}') IS NULL CREATE ROLE [{RoleApi}] AUTHORIZATION [dbo];");
        foreach (var (schema, permissions) in _apiPermissions)
        {
            // a schema belongs to the user that created it; before the permissions, because another owner removes them
            sql.AppendLine().Append(CultureInfo.InvariantCulture, $"IF (SELECT principal_id FROM sys.schemas WHERE name = '{schema}') <> DATABASE_PRINCIPAL_ID('dbo') ALTER AUTHORIZATION ON SCHEMA::[{schema}] TO [dbo];");
            foreach (var permission in permissions)
            {
                sql.AppendLine().Append(CultureInfo.InvariantCulture, $"IF NOT EXISTS (SELECT 1 FROM sys.database_permissions WHERE class_desc = 'SCHEMA' AND major_id = SCHEMA_ID('{schema}') AND grantee_principal_id = DATABASE_PRINCIPAL_ID('{RoleApi}') AND permission_name = '{permission}' AND state = 'G') GRANT {permission} ON SCHEMA::[{schema}] TO [{RoleApi}];");
            }
        }
        return sql.ToString();
    }

    private static string GetMemberSql(string role, string name) => $"IF ISNULL(IS_ROLEMEMBER({Text(role)}, {Text(name)}), 0) = 0 ALTER ROLE {Name(role)} ADD MEMBER {Name(name)};";

    private static async Task<bool> UserExistsAsync(SqlConnection connection, string name, CancellationToken cancellationToken)
        => await ScalarAsync(connection, "SELECT DATABASE_PRINCIPAL_ID(@value)", cancellationToken, name) != null;

    // it would get another password, or a user in the database without its rights
    private async Task CheckApiIsNotServerAdministratorAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        if (await IsServerAdministratorAsync(connection, _apiUserId, cancellationToken)) throw new InvalidOperationException($"The api can't use an administrator of the server: '{_apiUserId}' ({ConfigKeys.UserIdApi})");
    }

    private static async Task<bool> IsServerAdministratorAsync(SqlConnection connection, string name, CancellationToken cancellationToken)
        => !await IsAzureSqlDatabaseAsync(connection, cancellationToken) // has no such role
        && await ScalarAsync(connection, "SELECT IS_SRVROLEMEMBER('sysadmin', @value)", cancellationToken, name) is 1;

    private static bool IsUserOf(SqlConnectionStringBuilder connectionString, string name) => SignsInWithPassword(connectionString) && string.Equals(connectionString.UserID, name, StringComparison.OrdinalIgnoreCase);

    private static bool SignsInWithPassword(SqlConnectionStringBuilder connectionString)
        => !connectionString.IntegratedSecurity && connectionString.Authentication is SqlAuthenticationMethod.NotSpecified or SqlAuthenticationMethod.SqlPassword;

    private async Task<bool> CanSignInAsync(string name, string password, string database, CancellationToken cancellationToken)
    {
        var connectionString = new SqlConnectionStringBuilder(_migrations.ConnectionString) { Authentication = SqlAuthenticationMethod.NotSpecified, IntegratedSecurity = false, UserID = name, Password = password };
        try
        {
            await using var connection = await OpenAsync(connectionString, database, cancellationToken);
            return true;
        }
        catch (SqlException ex) when (ex.Number == ErrorLoginFailed)
        {
            return false;
        }
    }
    #endregion

    #region Connections and statements
    private static async Task<SqlConnection> OpenAsync(SqlConnectionStringBuilder connectionString, string database, CancellationToken cancellationToken)
    {
        var builder = new SqlConnectionStringBuilder(connectionString.ConnectionString)
        {
            ConnectRetryCount = 0, // otherwise it takes much longer to report that the database doesn't exist
            ConnectTimeout = Math.Max(connectionString.ConnectTimeout, 60), // a paused database in Azure has to start first
            InitialCatalog = database,
            Pooling = false, // the pool repeats an earlier error for a few seconds, e.g. that the database doesn't exist right after it was created
        };
        var connection = new SqlConnection(builder.ConnectionString)
        {
            // only for errors that Azure gives when a database is starting, moving or too busy
            RetryLogicProvider = SqlConfigurableRetryFactory.CreateExponentialRetryProvider(new SqlRetryLogicOption
            {
                DeltaTime = TimeSpan.FromSeconds(2),
                MaxTimeInterval = TimeSpan.FromSeconds(30),
                NumberOfTries = 6,
                TransientErrors = [40197, 40501, 40613],
            }),
        };
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    // two runs at once would both create the same user; until the connection closes, and not only for a transaction, because signing in as a new user waits for that
    // the time limit has to be below the one of a command (30 seconds), otherwise the message never shows
    // the priority: when a change of a user or permission and a query wait for each other, the query always wins, e.g. the one of a running api
    private static Task LockAsync(SqlConnection connection, CancellationToken cancellationToken) => ExecuteAsync(connection, """
        SET DEADLOCK_PRIORITY LOW;
        DECLARE @result int;
        EXEC @result = sp_getapplock @Resource = 'Access', @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 25000;
        IF @result < 0 THROW 50000, 'Another run is still changing the users of this database', 1;
        """, cancellationToken);

    private static async Task ExecuteAsync(SqlConnection connection, string sql, CancellationToken cancellationToken, SqlTransaction? transaction = null)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<object?> ScalarAsync(SqlConnection connection, string sql, CancellationToken cancellationToken, string? value = null)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        if (value != null) command.Parameters.AddWithValue("@value", value);
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is DBNull ? null : result;
    }

    // statements about users and databases can't have parameters, so a name or password only gets into one with these two
    internal static string Name(string value) => $"[{value.Replace("]", "]]", StringComparison.Ordinal)}]";

    internal static string Text(string value) => $"N'{value.Replace("'", "''", StringComparison.Ordinal)}'";
    #endregion
}
