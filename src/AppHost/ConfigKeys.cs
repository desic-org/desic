using Desic.Infrastructure.Data.Providers;

namespace Desic.AppHost;

// as environment variable names
public static class ConfigKeys
{
    public static string PasswordInitialization { get; } = ToEnvironmentVariable(ApplicationDatabaseConfigKeys.SqlServer.PasswordInitialization);
    public static string PasswordMigrations { get; } = ToEnvironmentVariable(ApplicationDatabaseConfigKeys.SqlServer.PasswordMigrations);
    public static string PasswordApi { get; } = ToEnvironmentVariable(ApplicationDatabaseConfigKeys.SqlServer.PasswordApi);

    private static string ToEnvironmentVariable(string key) => key.Replace(":", "__");
}
