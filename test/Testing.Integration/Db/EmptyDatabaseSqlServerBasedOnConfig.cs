using Microsoft.Data.SqlClient;

namespace Desic.Testing.Integration.Db;

public sealed class EmptyDatabaseSqlServerBasedOnConfig(SqlServerBasedOnConfig sqlServer, bool contained = true) : IDatabaseSqlServer
{
    private readonly bool _contained = contained;
    private IDatabaseSqlServer? _database;
    private readonly SqlServerBasedOnConfig _sqlServer = sqlServer;

    public SqlConnection GetSqlServerConnection() => _database?.GetSqlServerConnection() ?? throw Exceptions.DatabaseNotInitialized();
    public string GetConnectionString() => _database?.GetConnectionString() ?? throw Exceptions.DatabaseNotInitialized();
    public string DatabaseName => _database?.DatabaseName ?? throw Exceptions.DatabaseNotInitialized();

    public async ValueTask InitializeAsync()
    {
        _database = new EmptyDatabaseSqlServer(contained: _contained, connectionString: await _sqlServer.GetConnectionString());
        await _database.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_database != null) await _database.DisposeAsync();
    }
}
