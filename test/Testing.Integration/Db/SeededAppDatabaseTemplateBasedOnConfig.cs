namespace Desic.Testing.Integration.Db;

public sealed class SeededAppDatabaseTemplateBasedOnConfig : IDatabaseTemplate
{
    private IDatabaseTemplate? _database;
    private readonly IntegrationTestsOptions? _options = TestConfiguration.Options;
    private readonly SqlServerBasedOnConfig _sqlServer = new();

    public DbProvider DbProvider => _options?.DbProvider == DbProvider.Sqlite ? DbProvider.Sqlite : DbProvider.SqlServer;
    public IDatabase NewDatabase() => _database?.NewDatabase() ?? throw Exceptions.DatabaseNotInitialized();

    public async ValueTask InitializeAsync()
    {
        // make sure temporary directory for the database files exists
        var tempDirectoryPath = Path.Combine(Path.GetTempPath(), Constants.TestsTempDirectoryName);
        Directory.CreateDirectory(tempDirectoryPath);

        if (DbProvider == DbProvider.Sqlite)
        {
            Console.WriteLine($"Using database: {DbProvider}");
            _database = new SeededAppDatabaseTemplateSqlite(databaseDirectoryPath: tempDirectoryPath);
        }
        else // sql server
        {
            var databaseInitializerOptions = _options?.Databases?.Application?.SqlServer?.Initialization ?? throw new InvalidOperationException($"Database initializer options for {DbProvider} is not configured");
            _database = new SeededAppDatabaseTemplateSqlServer(connectionStringInitialization: await _sqlServer.GetConnectionString(), backupDirectoryPath: _sqlServer.IsContainer ? SqlServerContainer.BackupDirectoryPath : tempDirectoryPath,
                backupIsLocal: !_sqlServer.IsContainer, options: databaseInitializerOptions);
        }
        await _database.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_database != null) await _database.DisposeAsync();
        }
        finally
        {
            await _sqlServer.DisposeAsync();
        }
    }
}
