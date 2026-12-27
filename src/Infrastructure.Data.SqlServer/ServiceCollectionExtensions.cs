using Desic.Infrastructure.Data.Providers;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Infrastructure.Data.SqlServer;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection ConfigureApplicationDbContextForSqlServer(this IServiceCollection services, string? connectionString)
        => services.AddApplicationDbContext(
            dbProvider: DbProviders.SqlServer,
            connectionString: connectionString,
            migrationsAssembly: typeof(IAssemblyReference).Assembly.GetName().Name,
            checkSystemMode: false); // migrating and seeding work in every mode, e.g. during maintenance
}
