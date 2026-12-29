using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

using SqliteExceptionProcessor = EntityFramework.Exceptions.Sqlite.ExceptionProcessorExtensions;
using SqlServerExceptionProcessor = EntityFramework.Exceptions.SqlServer.ExceptionProcessorExtensions;

namespace Desic.Infrastructure.Data.Providers;

// the single place where the ApplicationDbContext is bound to a database provider; when adding a new provider add a case here
// (plus its collations and lock in DatabaseFacadeExtensions, and a parallel Infrastructure.Data.<Provider> library holding its migrations; see docs/architecture.md)
public static class ServiceCollectionExtensions
{
    // checkSystemMode: false is only for what has to work in every mode of the system, i.e. migrating and seeding; a new tool or job is checked
    public static IServiceCollection AddApplicationDbContext(this IServiceCollection services, string dbProvider, string? connectionString, string? migrationsAssembly = null, Action<IServiceProvider, DbContextOptionsBuilder>? configure = null, bool checkSystemMode = true)
        => services
            .AddApplicationDbContextInterceptors()
            .AddDbContext<ApplicationDbContext>((serviceProvider, options) =>
            {
                options.UseApplicationDbProvider(serviceProvider: serviceProvider, dbProvider: dbProvider, connectionString: connectionString, migrationsAssembly: migrationsAssembly, checkSystemMode: checkSystemMode);
                configure?.Invoke(serviceProvider, options);
            });

    // requires the services registered by AddApplicationDbContextInterceptors (also part of AddInfrastructure)
    public static DbContextOptionsBuilder UseApplicationDbProvider(this DbContextOptionsBuilder options, IServiceProvider serviceProvider, string dbProvider, string? connectionString, string? migrationsAssembly = null, bool checkSystemMode = true)
    {
        _ = dbProvider switch
        {
            DbProviders.Sqlite => SqliteExceptionProcessor.UseExceptionProcessor(options.UseSqlite(connectionString, x =>
            {
                if (migrationsAssembly != null) x.MigrationsAssembly(migrationsAssembly);
            })).AddInterceptors(SqliteLowerInterceptor.Instance),
            DbProviders.SqlServer => SqlServerExceptionProcessor.UseExceptionProcessor(options.UseSqlServer(connectionString, x =>
            {
                if (migrationsAssembly != null) x.MigrationsAssembly(migrationsAssembly);
            })),
            _ => throw new NotSupportedException($"Unsupported db provider: {dbProvider}"),
        };
        // a page of a list without any order is an error instead of a warning in the log: the database could return other items for the same page each time
        return options.ConfigureWarnings(x => x.Throw(CoreEventId.RowLimitingOperationWithoutOrderByWarning)).UseApplicationDbContextInterceptors(serviceProvider, checkSystemMode);
    }
}
