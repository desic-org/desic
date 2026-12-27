using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.Providers;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using ProviderConfigKeys = Desic.Infrastructure.Data.Providers.ApplicationDatabaseConfigKeys;

namespace Desic.Infrastructure.Tools.DbUpdater;

public static class ConfigurationExtensions
{
    public static string GetConnectionStringMigrations(this IConfiguration config)
    {
        var argument = config[ConfigKeys.ConnectionStringMigrations];
        if (config[ConfigKeys.DbProvider] == DbProviders.Sqlite)
        {
            return argument ?? config.GetConnectionString(DbProviders.Sqlite) ?? throw new InvalidOperationException($"The connection string ConnectionStrings:{DbProviders.Sqlite} is missing");
        }

        var result = argument == null ? config.GetSqlServerConnectionString(ConnectionStringType.Migrations) : config.AddSqlServerPassword(argument, ConnectionStringType.Migrations, name: $"--{ConfigKeys.ConnectionStringMigrations}");
        if (string.IsNullOrWhiteSpace(new SqlConnectionStringBuilder(result).InitialCatalog)) throw new InvalidOperationException("The connection string for the migrations has no Database");
        return result;
    }

    // of the administrator of the server; null: nothing is initialized, so the database and the user of the migrations have to exist
    public static string? GetConnectionStringInitialization(this IConfiguration config)
    {
        if (config[ConfigKeys.DbProvider] != DbProviders.SqlServer) // Sqlite has nothing to initialize
        {
            return config[ConfigKeys.ConnectionStringInitialization] == null ? null : throw new InvalidOperationException($"--{ConfigKeys.ConnectionStringInitialization} is only for {DbProviders.SqlServer}");
        }

        string result;
        if (config[ConfigKeys.ConnectionStringInitialization] is string argument)
        {
            result = config.AddSqlServerPassword(argument, ConnectionStringType.Initialization, name: $"--{ConfigKeys.ConnectionStringInitialization}");
        }
        else
        {
            // with only the argument for the migrations, an administrator in the settings can be the one of another server
            if (config[ConfigKeys.ConnectionStringMigrations] != null || string.IsNullOrWhiteSpace(config[ProviderConfigKeys.SqlServer.ConnectionStringInitialization])) return null;
            result = config.GetSqlServerConnectionString(ConnectionStringType.Initialization);
        }

        // otherwise the database would be created on one server, and be missing on the other
        var server = new SqlConnectionStringBuilder(result).DataSource;
        var serverMigrations = new SqlConnectionStringBuilder(config.GetConnectionStringMigrations()).DataSource;
        if (!string.Equals(server, serverMigrations, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException($"The connection strings for the initialization and the migrations have different servers: {server} and {serverMigrations}");
        return result;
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
