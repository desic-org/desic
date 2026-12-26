using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace Desic.Testing.Integration.Db;

// class is sealed for simper IAsyncLifetime implementation
// see https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/implementing-disposeasync#sealed-alternative-async-dispose-pattern
public sealed class SqlServerContainer(string image = Containers.DefaultImageSqlServer) : ISqlServer
{
    public const string BackupDirectoryPath = "/var/opt/mssql/data"; // in the container, so its files are removed together with it

    private string? _connectionString;
    private readonly MsSqlContainer _container = new MsSqlBuilder(image).Build();
    private readonly string _image = image;

    public SqlConnection GetSqlServerConnection() => new(_connectionString ?? throw Exceptions.DatabaseNotInitialized());
    public string GetConnectionString() => _connectionString ?? throw Exceptions.DatabaseNotInitialized();

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        Console.WriteLine($"Successfully started SqlServer container created from image: {_image}");

        // this is a master (sa) database connection
        // the time limits are longer than the defaults (15 and 30 seconds), because restoring databases is slow when the tests run in several checkouts at the same time
        _connectionString = new SqlConnectionStringBuilder(_container.GetConnectionString()) { ConnectTimeout = 60, CommandTimeout = 180 }.ConnectionString;

        using var connection = GetSqlServerConnection();
        await connection.OpenAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _container.DisposeAsync();
    }
}
