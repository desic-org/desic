using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.Sqlite;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Testing.Integration.Db;

// class is sealed for simper IAsyncLifetime implementation
// see https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/implementing-disposeasync#sealed-alternative-async-dispose-pattern
public sealed class SeededAppDatabaseTemplateSqlite(string? databaseDirectoryPath = null) : IDatabaseTemplate, IDatabaseSqlite
{
    private readonly EmptyDatabaseSqlite _database = new(databaseDirectoryPath: databaseDirectoryPath, databaseNamePrefix: $"{Constants.DatabaseName.ToLowerInvariant()}_template");

    public string DatabaseDirectoryPath => _database.DatabaseDirectoryPath;
    public string DatabaseFilePath => _database.DatabaseFilePath;
    public string DatabaseFileName => _database.DatabaseFileName;
    public string DatabaseName => _database.DatabaseName;
    public SqliteConnection GetSqliteConnection() => _database.GetSqliteConnection();
    public string GetConnectionString() => _database.GetConnectionString();
    public IDatabase NewDatabase() => new SeededAppDatabaseSqlite(databaseTemplateFilePath: _database.DatabaseFilePath);

    public async ValueTask InitializeAsync()
    {
        await _database.InitializeAsync();

        var connectionString = _database.GetConnectionString();

        using var host = ApplicationDbContextFactory.CreateHostBuilder(["--connection", connectionString, "--environment", Constants.TestEnvironmentName]).Build();
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDatabaseUpdater>().UpdateAsync(migrate: true, seed: true);
    }

    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync();
    }
}
