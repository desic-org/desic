using Desic.Api.Tests.Functional.TestSupport;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Hosting;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using System.Diagnostics;

namespace Desic.Api.Tests.Functional;

public class TestWebAppDependencyTests : IAsyncLifetime
{
    private static readonly TimeSpan _readyPollingInterval = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan _readyTimeout = TimeSpan.FromSeconds(60); // only reached if something is wrong, increase it if the startup tasks can take longer
    private static OpenApiDocument? _openApiDocument; // the same for every test, so only generated once (or a few times by tests starting simultaneously)
    private readonly TestWebApplicationFactory<Program> _factory;
    protected readonly HttpClient HttpClient;
    protected readonly ITestOutputHelper? Output;
    protected IServiceProvider Services => _factory.Services;

    public TestWebAppDependencyTests(SeededAppDatabase testDatabase, ITestOutputHelper? output = null, bool authenticated = true)
    {
        _factory = new TestWebApplicationFactory<Program>(testDatabase.GetConnectionString(), testDatabase.DbProvider);
        // every response is compared to the OpenAPI document; unlike CreateClient this never follows redirects
        HttpClient = _factory.CreateDefaultClient(
            baseAddress: new Uri("https://localhost"), // to avoid https redirection warnings when using https redirection middleware
            handlers: new OpenApiContractHandler(GetOpenApiDocument));
        if (!authenticated) HttpClient.DefaultRequestHeaders.Authorization = null;
        Output = output;
    }

    // runs before each test: waits until the api is ready to accept traffic, as an orchestrator would, since startup tasks run in the background (see StartupBackgroundService)
    public virtual async ValueTask InitializeAsync()
    {
        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            using var response = await HttpClient.GetAsync("/v1/healthz/ready", TestContext.Current.CancellationToken);
            if (response.IsSuccessStatusCode) return;
            if (stopwatch.Elapsed > _readyTimeout) Assert.Fail($"The api was not ready within {_readyTimeout.TotalSeconds} seconds (last status code: {(int)response.StatusCode}), see the log for the failing health check");
            await Task.Delay(_readyPollingInterval, TestContext.Current.CancellationToken);
        }
    }

    public virtual async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    protected async Task<OpenApiDocument> GetOpenApiDocument()
        => _openApiDocument ??= await Services.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1").GetOpenApiDocumentAsync(TestContext.Current.CancellationToken);
}
