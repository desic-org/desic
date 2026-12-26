using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.Providers;
using Desic.Infrastructure.Data.SqlServer;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Testing.Integration.Db;

// class is sealed for simper IAsyncLifetime implementation
// see https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/implementing-disposeasync#sealed-alternative-async-dispose-pattern
public sealed class SeededAppDatabaseTemplateSqlServer(string connectionStringInitialization, string backupDirectoryPath, bool backupIsLocal, InitializeApplicationDatabaseOptions options) : IDatabaseTemplate, IDatabaseSqlServer
{
    private List<SqlServerDatabaseFile>? _backupFileList;
    private string? _connectionStringApi;
    private readonly string _connectionStringInitialization = connectionStringInitialization;
    private string? _connectionStringMigrations;
    private bool? _contained;
    private readonly string _backupDirectoryPath = backupDirectoryPath;
    private readonly bool _backupIsLocal = backupIsLocal; // otherwise it is in a container, with a linux path
    private string? _databaseBackupFilePath;
    private readonly InitializeApplicationDatabaseOptions _options = options;
    private readonly string _databaseName = $"{Constants.DatabaseName.ToLowerInvariant()}_template_{Guid.CreateVersion7():N}";

    public IReadOnlyList<SqlServerDatabaseFile> GetBackupFileList() => _backupFileList?.AsReadOnly() ?? throw Exceptions.DatabaseNotInitialized();
    public string BackupFilePath => _databaseBackupFilePath ?? throw Exceptions.DatabaseNotInitialized();
    public string ConnectionStringApi => _connectionStringApi ?? throw Exceptions.DatabaseNotInitialized();
    public string ConnectionStringInitialization => _connectionStringInitialization ?? throw Exceptions.DatabaseNotInitialized();
    public string ConnectionStringMigrations => _connectionStringMigrations ?? throw Exceptions.DatabaseNotInitialized();
    public string DatabaseName => _databaseName;
    public SqlConnection GetSqlServerConnection() => new(_connectionStringInitialization ?? throw Exceptions.DatabaseNotInitialized());
    public string GetConnectionString() => _connectionStringInitialization ?? throw Exceptions.DatabaseNotInitialized();
    public bool IsContained => _contained ?? throw Exceptions.DatabaseNotInitialized();
    public InitializeApplicationDatabaseUsersOptions UsersOptions => _options.Users ?? throw Exceptions.DatabaseNotInitialized();

    public IDatabase NewDatabase()
    {
        if (string.IsNullOrEmpty(_databaseBackupFilePath)) throw Exceptions.DatabaseNotInitialized();
        return new SeededAppDatabaseSqlServer(databaseTemplate: this);
    }

    public async ValueTask InitializeAsync()
    {
        // without the user and password for the initialization, otherwise a wrong setting could make the tests use a user with permission for everything
        var connectionStringDatabase = new SqlConnectionStringBuilder(_connectionStringInitialization) { InitialCatalog = _databaseName, IntegratedSecurity = false, UserID = string.Empty, Password = string.Empty }.ConnectionString;

        var hostBuilder = ApplicationDbContextFactory.CreateHostBuilder(["--ConnectionStrings:SqlServer", connectionStringDatabase, "--environment", Constants.TestEnvironmentName]);
        _connectionStringMigrations = hostBuilder.Configuration.GetSqlServerConnectionString(ConnectionStringType.Migrations);
        hostBuilder.Services.AddSqlServerInfrastructure(hostBuilder.Configuration, _connectionStringMigrations); // re-add with migrations connection string
        using var host = hostBuilder.Build();
        using var scope = host.Services.CreateScope();

        // create/initialize the database
        var initializer = scope.ServiceProvider.GetRequiredService<ApplicationDatabaseInitializer>();
        await initializer.InitializeAsync(connectionString: _connectionStringInitialization, databaseName: _databaseName);
        Console.WriteLine($"Successfully initialized database: {_databaseName}");

        _contained = await SqlServerOperations.IsContained(_connectionStringInitialization, _databaseName);

        // apply migrations
        using var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.Database.MigrateAsync();
        Console.WriteLine($"Successfully migrated database: {_databaseName}");

        // ensure can connect to the database as the api user
        var hostConfiguration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        _connectionStringApi = hostConfiguration.GetSqlServerConnectionString(ConnectionStringType.Api);
        using var connection = new SqlConnection(_connectionStringApi);
        await connection.OpenAsync();
        await connection.CloseAsync();
        Console.WriteLine($"Successfully connected to database [{_databaseName}] as api user");

        var databaseBackupFilePath = _backupIsLocal ? Path.Combine(_backupDirectoryPath, $"{_databaseName}.bak") : $"{_backupDirectoryPath}/{_databaseName}.bak";
        _backupFileList = await SqlServerOperations.BackupDatabaseReturningFileList(connectionString: _connectionStringInitialization, databaseBackupFilePath: databaseBackupFilePath, databaseName: _databaseName);
        _databaseBackupFilePath = databaseBackupFilePath;
        Console.WriteLine($"Successfully backed up database: {_databaseBackupFilePath}");
    }

    public async ValueTask DisposeAsync()
    {
        if (_backupIsLocal && !string.IsNullOrEmpty(_databaseBackupFilePath)) try { File.Delete(_databaseBackupFilePath); } catch { /* nothing */ }
        await SqlServerOperations.DropDatabase(connectionString: _connectionStringInitialization, databaseName: _databaseName);
    }
}
