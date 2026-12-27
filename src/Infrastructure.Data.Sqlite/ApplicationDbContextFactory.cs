using Desic.Domain;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Desic.Infrastructure.Data.Sqlite;

public sealed class ApplicationDbContextFactory : IDisposable, IDesignTimeDbContextFactory<ApplicationDbContext>
{
    private bool _disposed;
    private IHost? _host;
    private IServiceScope? _scope;

    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var hostBuilder = CreateHostBuilder(args);
        _host = hostBuilder.Build();
        _scope = _host.Services.CreateScope();
        var result = _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return result;
    }

    public static HostApplicationBuilder CreateHostBuilder(string[] args)
    {
        var result = Host.CreateApplicationBuilder(args);
        result.Configuration.Sources.Insert(0, new JsonConfigurationSource() { Path = JsonConfigurationSources.AppSettingsFileNameSqlite, Optional = true });
        result.Services
            .AddDomain()
            .AddInfrastructure()
            .AddSqliteInfrastructure(result.Configuration);
        return result;
    }

    #region IDisposable
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    private void Dispose(bool disposing)
    {
        if (_disposed) return;

        if (disposing)
        {
            _host?.Dispose();
            _scope?.Dispose();
            _host = null;
            _scope = null;
        }

        _disposed = true;
    }
    #endregion
}
