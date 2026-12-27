using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.Providers;
using Microsoft.Extensions.Configuration;

namespace Desic.Infrastructure.Tools.DbUpdater;

public static class ConfigurationExtensions
{
    public static string GetConnectionStringInitialization(this IConfiguration config)
    {
        var result = config.GetValue<string>(ConfigKeys.ConnectionStringInitialization);
        if (result != null) return result;
        return config.GetSqlServerConnectionString(ConnectionStringType.Initialization);
    }

    public static string GetConnectionStringMigrations(this IConfiguration config)
    {
        var result = config.GetValue<string>(ConfigKeys.ConnectionStringMigrations);
        if (result != null) return result;
        return config.GetValue<string>(ConfigKeys.DbProvider) switch
        {
            DbProviders.Sqlite => config.GetConnectionString(DbProviders.Sqlite) ?? throw new InvalidOperationException($"Connection string is not configured: {DbProviders.Sqlite}"),
            _ => config.GetSqlServerConnectionString(ConnectionStringType.Migrations),
        };
    }

    public static bool InitializationEnabled(this IConfiguration config)
    {
        return config.GetValue(Data.SqlServer.ConfigKeys.InitializationEnabled, false);
    }

    public static bool MigrationsEnabled(this IConfiguration config)
    {
        return config.GetValue(Data.ApplicationDatabaseConfigKeys.MigrationsEnabled, false);
    }

    public static bool SeedingEnabled(this IConfiguration config)
    {
        return config.GetValue(Data.ApplicationDatabaseConfigKeys.SeedingEnabled, false);
    }
}
