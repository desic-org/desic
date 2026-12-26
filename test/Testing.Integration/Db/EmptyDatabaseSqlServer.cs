using Microsoft.Data.SqlClient;

namespace Desic.Testing.Integration.Db;

// class is sealed for simpler IAsyncLifetime implementation
// see https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/implementing-disposeasync#sealed-alternative-async-dispose-pattern
public sealed class EmptyDatabaseSqlServer : IDatabaseSqlServer
{
    private readonly string _connectionString;
    private readonly bool _contained;
    private readonly string _connectionStringDatabase;
    private readonly DatabaseCreator? _databaseCreator;
    private readonly string _databaseName;

    public EmptyDatabaseSqlServer(string connectionString, bool contained = true, string? databaseNamePrefix = null, DatabaseCreator? databaseCreator = null)
    {
        _connectionString = connectionString;
        _contained = contained;
        _databaseCreator = databaseCreator;
        _databaseName = $"{databaseNamePrefix ?? Constants.DatabaseName.ToLowerInvariant()}_{Guid.CreateVersion7():N}"; // uuidv7 will be easier to sort in file explorer for debugging purposes
        _connectionStringDatabase = new SqlConnectionStringBuilder(_connectionString) { InitialCatalog = _databaseName }.ConnectionString;
    }

    public SqlConnection GetSqlServerConnection() => new(_connectionStringDatabase ?? throw Exceptions.DatabaseNotInitialized());
    public string GetConnectionString() => _connectionStringDatabase ?? throw Exceptions.DatabaseNotInitialized();
    public string GetConnectionStringMaster() => _connectionString;
    public string DatabaseName => _databaseName;
    public delegate Task DatabaseCreator(string connectionString, string databaseName, bool contained);

    public async ValueTask InitializeAsync()
    {
        if (_databaseCreator != null) await _databaseCreator(_connectionString, _databaseName, _contained);
        else await SqlServerOperations.CreateDatabase(connectionString: _connectionString, contained: _contained, databaseName: _databaseName);
        Console.WriteLine($"Successfully created database [{_databaseName}] with contained = {_contained}");

        using var connection = GetSqlServerConnection();
        await connection.OpenAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await SqlServerOperations.DropDatabase(connectionString: _connectionString, databaseName: _databaseName);
    }
}
