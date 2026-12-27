using Desic.Infrastructure.Data.TestData;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Infrastructure.Data.SqlServer;

public static class DependencyInjection
{
    public static IServiceCollection AddSqlServerInfrastructure(this IServiceCollection services, IConfiguration config, string? connectionString = null)
    {
        services.AddOptions<InitializeApplicationDatabaseOptions>().BindConfiguration(ConfigKeys.SectionInitialization).ValidateDataAnnotations().ValidateOnStart();
        services
            .AddScoped<ApplicationDatabaseInitializer>()
            .AddTestDataSeeding() // test data is only seeded when enabled by configuration (Seeding:Test:Enabled)
            .ConfigureApplicationDbContextForSqlServer(connectionString: connectionString ?? config.GetValue("connection", config.GetConnectionString(DbProviders.SqlServer)));
        return services;
    }
}
