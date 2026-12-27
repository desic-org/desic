using Desic.Infrastructure.Data.Providers;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Infrastructure.Data.Sqlite;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection ConfigureApplicationDbContextForSqlite(this IServiceCollection services, string? connectionString)
        => services.AddApplicationDbContext(
            dbProvider: DbProviders.Sqlite,
            connectionString: connectionString,
            migrationsAssembly: typeof(IAssemblyReference).Assembly.GetName().Name,
            checkSystemMode: false); // migrating and seeding work in every mode, e.g. during maintenance
}
