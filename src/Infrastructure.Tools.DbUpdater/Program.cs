using Desic.Domain;
using Desic.Infrastructure;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.Sqlite;
using Desic.Infrastructure.Data.SqlServer;
using Desic.Infrastructure.Tools.DbUpdater;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Reflection;
using ConfigKeys = Desic.Infrastructure.Tools.DbUpdater.ConfigKeys;

const string logCategory = "Desic.Infrastructure.Tools.DbUpdater";

// the exit code is only 0 when everything that was asked for is done
IHost host;
try
{
    host = CreateHost(args);
}
catch (Exception ex) // e.g. a missing setting; there is no host yet to log it
{
    using var loggerFactory = LoggerFactory.Create(x => x.AddConsole());
    loggerFactory.CreateLogger(logCategory).LogError(ex, "Nothing was changed, because the settings are not valid");
    return 1;
}

using (host)
{
    try
    {
        await host.StartAsync(); // checks the options, and from now on a signal to stop cancels ApplicationStopping
    }
    catch // already logged by the host
    {
        return 1;
    }

    var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(logCategory);
    var stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
    try
    {
        await Update(host.Services, logger, stopping);
        return 0;
    }
    catch (Exception ex) when (stopping.IsCancellationRequested) // not only OperationCanceledException, because SqlClient sometimes reports a cancelled command as a SqlException
    {
        logger.LogWarning(ex, "Stopped before everything was done, run it again to finish");
        return 1;
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "The database is not up to date, because of an error");
        return 1;
    }
}

static IHost CreateHost(string[] args)
{
    // the settings files are next to the tool, and not in the current directory, which depends on how the tool is started
    var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { ContentRootPath = AppContext.BaseDirectory });
    var config = builder.Configuration;
    config.Sources.Insert(0, new JsonConfigurationSource() { Path = "sqlserver.appsettings.json", Optional = true });
    config.Sources.Insert(0, new JsonConfigurationSource() { Path = "sqlite.appsettings.json", Optional = true });
    config.AddCommandLine(args, new Dictionary<string, string>
    {
        { "-c", ConfigKeys.ConnectionStringMigrations },
        { "-ci", ConfigKeys.ConnectionStringInitialization },
        { "-p", ConfigKeys.DbProvider },
        { "--provider", ConfigKeys.DbProvider },
    });

    builder.Services.AddDomain().AddInfrastructure();
    var dbProvider = config.GetValue<string>(ConfigKeys.DbProvider) ?? throw new InvalidOperationException("Database provider could not be determined");
    switch (dbProvider)
    {
        case DbProviders.Sqlite:
            builder.Services.AddSqliteInfrastructure(config: config, connectionString: config.GetConnectionStringMigrations());
            break;
        case DbProviders.SqlServer:
            builder.Services.AddSqlServerInfrastructure(config: config, connectionString: config.GetConnectionStringMigrations());
            break;
        default:
            throw new NotSupportedException($"Unsupported database provider: {dbProvider}");
    }
    _ = config.GetConnectionStringInitialization(); // so that a wrong one is an error before anything is changed
    return builder.Build();
}

static async Task Update(IServiceProvider services, ILogger logger, CancellationToken cancellationToken)
{
    logger.LogInformation("Version: {Version}", typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    var config = services.GetRequiredService<IConfiguration>();
    var connectionStringInitialization = config.GetConnectionStringInitialization();
    var initialize = connectionStringInitialization != null;
    var migrate = config.MigrationsEnabled();
    var seed = config.SeedingEnabled();
    logger.LogInformation("Initialize: {Initialize}, migrate: {Migrate}, seed: {Seed}", initialize, migrate, seed);
    if (!initialize && !migrate && !seed) throw new InvalidOperationException("Nothing to do, because initializing, migrating and seeding are all turned off");

    await using var scope = services.CreateAsyncScope();
    var connection = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.GetDbConnection();
    logger.LogInformation("Server: {Server}, database: {Database}", connection.DataSource, connection.Database); // never the connection string, which can have a password
    if (connectionStringInitialization != null)
    {
        await scope.ServiceProvider.GetRequiredService<ApplicationDatabaseInitializer>().InitializeAsync(connectionString: connectionStringInitialization, databaseName: connection.Database, cancellationToken: cancellationToken);
    }
    if (migrate || seed) await scope.ServiceProvider.GetRequiredService<ApplicationDatabaseUpdater>().UpdateAsync(migrate: migrate, seed: seed, cancellationToken: cancellationToken);
}
