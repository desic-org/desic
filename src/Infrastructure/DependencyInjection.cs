using Desic.Application.CldrLocales;
using Desic.Application.Common.Interfaces;
using Desic.Application.SystemStatuses;
using Desic.Infrastructure.Common;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.CldrLocales;
using Desic.Infrastructure.Data.EntityTypes;
using Desic.Infrastructure.Data.IanaTimeZones;
using Desic.Infrastructure.Data.Interceptors;
using Desic.Infrastructure.Data.Iso3166Countries;
using Desic.Infrastructure.Data.Labels;
using Desic.Infrastructure.Data.Resources;
using Desic.Infrastructure.Data.Roles;
using Desic.Infrastructure.Data.UserRoles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Desic.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddOptions<SeedApplicationDatabaseOptions>().BindConfiguration(ApplicationDatabaseConfigKeys.SectionSeeding);
        services.AddOptions<SystemStatusOptions>().BindConfiguration(SystemStatusOptions.SectionName).ValidateOnStart();
        services
            .AddSingleton<IValidateOptions<SystemStatusOptions>, SystemStatusOptionsValidator>()
            .AddApplicationDbContextInterceptors()
            .AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<ApplicationDbContext>())
            .AddSingleton<ICldrLocales, CldrLocalesReader>()
            .AddApplicationDatabaseUpdater();
        return services;
    }

    // only used by the DbUpdater and the databases of the tests; scoped like the ApplicationDbContext they use
    private static IServiceCollection AddApplicationDatabaseUpdater(this IServiceCollection services)
        => services
            .AddSingleton<CsvResourceReader>()
            .AddScoped<AdministratorSeeder>()
            .AddScoped<ApplicationDatabaseSeeder>()
            .AddScoped<ApplicationDatabaseUpdater>()
            .AddScoped<EntityTypesSeeder>()
            .AddScoped<IanaTimeZonesSeeder>()
            .AddScoped<Iso3166CountriesSeeder>()
            .AddScoped<LabelsSeeder>()
            .AddScoped<RolesSeeder>();

    // the services the ApplicationDbContext interceptors depend on (see DbContextOptionsBuilderExtensions.UseApplicationDbContextInterceptors);
    // TryAdd so hosts can register their own implementations (e.g. an authenticated-user aware ICurrentActor, or a fake TimeProvider) beforehand
    public static IServiceCollection AddApplicationDbContextInterceptors(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<ICurrentActor, SystemCurrentActor>();
        services.TryAddScoped<AuditingInterceptor>();
        services.TryAddScoped<SystemModeInterceptor>(); // AddInfrastructure binds its options to the configuration
        services.TryAddScoped<SystemStatusAccessor>();
        return services;
    }
}
