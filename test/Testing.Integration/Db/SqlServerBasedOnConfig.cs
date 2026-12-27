namespace Desic.Testing.Integration.Db;

// the sql server that all tests of a project share: one container, or a locally running server
// a test project that uses empty databases needs it as an assembly fixture; the template of the seeded databases has its own
// a container only starts when the connection string is needed, so in a project with this fixture the tests that don't use sql server also work without docker
public sealed class SqlServerBasedOnConfig : IAsyncDisposable
{
    private readonly Lazy<Task<string>> _connectionString;
    private SqlServerContainer? _container;
    private readonly IntegrationTestsOptions _options = TestConfiguration.Options;

    public SqlServerBasedOnConfig() => _connectionString = new(Start);

    public bool IsContainer => _options.DbProviders?.SqlServer?.UseContainer ?? false;

    // of the master database, with permission for everything
    public Task<string> GetConnectionString() => _connectionString.Value;

    private async Task<string> Start()
    {
        if (!IsContainer)
        {
            Console.WriteLine($"Using database: {DbProvider.SqlServer} (local)");
            return SqlServerOperations.WithLongerTimeLimits(_options.ConnectionStrings?.SqlServer ?? throw new InvalidOperationException($"Connection string for local {DbProvider.SqlServer} could not be determined"));
        }
        var image = _options.DbProviders?.SqlServer?.ContainerImage ?? Containers.DefaultImageSqlServer;
        Console.WriteLine($"Using database: {DbProvider.SqlServer} (container) {image}");
        _container = new SqlServerContainer(image);
        await _container.InitializeAsync();
        return _container.GetConnectionString();
    }

    public async ValueTask DisposeAsync()
    {
        if (_container != null) await _container.DisposeAsync();
    }
}
