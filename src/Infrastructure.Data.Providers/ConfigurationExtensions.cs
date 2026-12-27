using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace Desic.Infrastructure.Data.Providers;

// no error may contain a value of a setting, only its name: a connection string can have a password
public static class ConfigurationExtensions
{
    public static string GetSqlServerConnectionString(this IConfiguration config, ConnectionStringType type)
    {
        var name = type == ConnectionStringType.Initialization ? ApplicationDatabaseConfigKeys.SqlServer.ConnectionStringInitialization : ApplicationDatabaseConfigKeys.SqlServer.ConnectionString;
        return config.AddSqlServerPassword(connectionString: config[name], type: type, name: name);
    }

    // a connection string is used as it is; only when it signs in with a user and has no password, the setting with the password of that user is added
    // name: of the setting or argument with the connection string, for the errors
    public static string AddSqlServerPassword(this IConfiguration config, string? connectionString, ConnectionStringType type, string name)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) throw new InvalidOperationException($"The connection string {name} is missing");

        var builder = Parse(connectionString, name);
        if (builder.IntegratedSecurity || builder.Authentication is not (SqlAuthenticationMethod.NotSpecified or SqlAuthenticationMethod.SqlPassword)) return connectionString;
        if (string.IsNullOrWhiteSpace(builder.UserID)) throw new InvalidOperationException($"The connection string {name} has no User ID, and doesn't sign in in another way");
        if (!string.IsNullOrEmpty(builder.Password)) return connectionString;

        var passwordKey = type switch
        {
            ConnectionStringType.Api => ApplicationDatabaseConfigKeys.SqlServer.PasswordApi,
            ConnectionStringType.Initialization => ApplicationDatabaseConfigKeys.SqlServer.PasswordInitialization,
            ConnectionStringType.Migrations => ApplicationDatabaseConfigKeys.SqlServer.PasswordMigrations,
            _ => throw new NotSupportedException($"Unsupported connection string: {type}"),
        };
        var password = config[passwordKey];
        if (string.IsNullOrEmpty(password)) throw new InvalidOperationException($"The connection string {name} has no password, and the setting {passwordKey} is missing (for development see Secrets in development.md)");
        builder.Password = password;
        return builder.ConnectionString;
    }

    private static SqlConnectionStringBuilder Parse(string connectionString, string name)
    {
        try
        {
            return new SqlConnectionStringBuilder(connectionString);
        }
        catch
        {
            // without the original error, because that can show a part of a password: one with a ; that isn't between quotes is read as the next keyword
            throw new InvalidOperationException($"The connection string {name} is not valid. Put a password that contains ; or = between quotes, or in its own setting");
        }
    }
}
