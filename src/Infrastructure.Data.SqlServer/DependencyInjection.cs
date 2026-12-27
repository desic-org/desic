using Desic.Infrastructure.Data.TestData;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ConfigKeys = Desic.Infrastructure.Data.Providers.ApplicationDatabaseConfigKeys.SqlServer;

namespace Desic.Infrastructure.Data.SqlServer;

public static class DependencyInjection
{
    // connectionStringInitialization: of the administrator of the server; null: the database and the user of the migrations have to exist
    public static IServiceCollection AddSqlServerInfrastructure(this IServiceCollection services, IConfiguration config, string? connectionString = null, string? connectionStringInitialization = null)
    {
        connectionString ??= config.GetValue("connection", config.GetConnectionString(DbProviders.SqlServer));
        return services
            .AddScoped<IApplicationDatabaseInitializer>(provider => new ApplicationDatabaseInitializer(provider.GetRequiredService<ILogger<ApplicationDatabaseInitializer>>(), new InitializeApplicationDatabaseOptions
            {
                ApiPassword = config[ConfigKeys.PasswordApi] is { Length: > 0 } password ? password : null,
                ApiUserId = config[ConfigKeys.UserIdApi] is { Length: > 0 } userId ? userId : "api",
                ConnectionStringInitialization = connectionStringInitialization,
                ConnectionStringMigrations = connectionString ?? throw new InvalidOperationException($"The connection string {ConfigKeys.ConnectionString} is missing"),
                Contained = config.GetValue(ConfigKeys.Contained, true),
            }))
            .AddTestDataSeeding() // test data is only seeded when enabled by configuration (Seeding:Test:Enabled)
            .ConfigureApplicationDbContextForSqlServer(connectionString: connectionString);
    }
}
