using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.Sqlite;
using Desic.Infrastructure.Data.SqlServer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Reflection;

namespace Desic.Infrastructure.Tools.DbUpdater;

public class WorkerService(IConfiguration config, IHostApplicationLifetime hostApplicationLifetime, ILogger<WorkerService> logger, IServiceProvider serviceProvider) : BackgroundService
{
    private readonly IConfiguration _config = config;
    private int? _exitCode;
    private readonly IHostApplicationLifetime _hostApplicationLifetime = hostApplicationLifetime;
    private readonly ILogger<WorkerService> _logger = logger;
    private readonly IServiceProvider _serviceProvider = serviceProvider;

    private const string MigrationsConnectionStringSentinel = "migrations";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Version: {Version}", typeof(WorkerService).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

        var initializationPerformed = false;
        var migrationsPerformed = false;

        var dbProvider = _config.GetValue<string>(ConfigKeys.DbProvider);
        if (dbProvider == null)
        {
            _logger.LogError("Database provider could not be determined");
            StopApplication(exitCode: 1);
            return;
        }

        // initialization
        if (_config.InitializationEnabled())
        {
            initializationPerformed = await PerformInitialization(dbProvider: dbProvider, cancellationToken: stoppingToken);
        }
        else
        {
            _logger.LogInformation("Skipping initialization because it is not enabled");
        }

        // migrations
        if (_config.MigrationsEnabled())
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            try
            {
                await context.Database.MigrateAsync(stoppingToken);
            }
            catch when (dbProvider == DbProviders.Sqlite && !stoppingToken.IsCancellationRequested) // when stopped it can still be waiting for the lock of another process
            {
                await context.Database.ReleaseMigrationsLockAsync(_logger); // only needed because of a bug in EF Core, see ReleaseMigrationsLockAsync
                throw;
            }
            migrationsPerformed = true;
        }
        else
        {
            _logger.LogInformation("Skipping migrations because it is not enabled");
        }

        if (!initializationPerformed && !migrationsPerformed)
        {
            _logger.LogError("No initialization or migrations occurred because they are not enabled");
            StopApplication(exitCode: 1);
            return;
        }

        StopApplication(exitCode: 0);
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        Environment.ExitCode = _exitCode.GetValueOrDefault(-1);
        return base.StopAsync(cancellationToken);
    }

    private void StopApplication(int? exitCode = null)
    {
        if (exitCode.HasValue) _exitCode = exitCode.Value;
        _hostApplicationLifetime.StopApplication();
    }

    private async Task<bool> PerformInitialization(string dbProvider, CancellationToken cancellationToken)
    {
        if (dbProvider == DbProviders.SqlServer)
        {
            var connectionString = _config.GetConnectionStringInitialization(); // only resolved for providers that support initialization
            if (connectionString == MigrationsConnectionStringSentinel)
            {
                connectionString = _config.GetConnectionStringMigrations();
                _logger.LogDebug("Using migrations connection string for initialization");
            }

            using var scope = _serviceProvider.CreateScope();
            var initializer = scope.ServiceProvider.GetRequiredService<ApplicationDatabaseInitializer>();
            await initializer.InitializeAsync(connectionString: connectionString, cancellationToken: cancellationToken);
            return true;
        }
        else
        {
            _logger.LogWarning("Initialization will be skipped as the specified database provider does not currently support it");
        }
        return false;
    }
}