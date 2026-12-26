using Desic.Infrastructure.Data.Providers;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Infrastructure.Data.Sqlite;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection ConfigureApplicationDbContextForSqlite(this IServiceCollection services, string? connectionString, bool setMigrationsAssembly = false, bool useSeeding = false)
        => services.AddApplicationDbContext(
            dbProvider: DbProviders.Sqlite,
            connectionString: connectionString,
            migrationsAssembly: setMigrationsAssembly ? typeof(IAssemblyReference).Assembly.GetName().Name : null,
            configure: useSeeding ? (serviceProvider, options) => options.UseApplicationDbContextSeeding(serviceProvider) : null,
            checkSystemMode: false); // migrating and seeding work in every mode, e.g. during maintenance
}
