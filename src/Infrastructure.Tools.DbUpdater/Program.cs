using Desic.Domain;
using Desic.Infrastructure;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.Sqlite;
using Desic.Infrastructure.Data.SqlServer;
using Desic.Infrastructure.Tools.DbUpdater;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

// the settings files are next to the tool, and not in the current directory, which depends on how the tool is started
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { ContentRootPath = AppContext.BaseDirectory });
var config = builder.Configuration;
config.Sources.Insert(0, new JsonConfigurationSource() { Path = "sqlserver.appsettings.json", Optional = true });
config.Sources.Insert(0, new JsonConfigurationSource() { Path = "sqlite.appsettings.json", Optional = true });
var mappings = new Dictionary<string, string>
{
    { "-c", Desic.Infrastructure.Tools.DbUpdater.ConfigKeys.ConnectionStringMigrations },
    { "-ci", Desic.Infrastructure.Tools.DbUpdater.ConfigKeys.ConnectionStringInitialization },
    { "-p", Desic.Infrastructure.Tools.DbUpdater.ConfigKeys.DbProvider },
    { "--provider", Desic.Infrastructure.Tools.DbUpdater.ConfigKeys.DbProvider },
};
config.AddCommandLine(args, mappings);

var dbProvider = config.GetValue<string>(Desic.Infrastructure.Tools.DbUpdater.ConfigKeys.DbProvider) ?? throw new InvalidOperationException("Database provider could not be determined");

builder.Services.AddDomain().AddInfrastructure();
builder.Services.AddHostedService<WorkerService>();

var connectionStringMigrations = config.GetConnectionStringMigrations();

switch (dbProvider)
{
    case DbProviders.Sqlite:
        builder.Services.AddSqliteInfrastructure(config: config, connectionString: connectionStringMigrations);
        break;
    case DbProviders.SqlServer:
        builder.Services.AddSqlServerInfrastructure(config: config, connectionString: connectionStringMigrations);
        break;
    default:
        throw new NotSupportedException($"Unsupported database provider: {dbProvider}");
}

using IHost host = builder.Build();

await host.RunAsync();