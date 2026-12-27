using Desic.Infrastructure.Data.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Infrastructure.Data;

public static class DbContextOptionsBuilderExtensions
{
    // requires the services registered by DependencyInjection.AddApplicationDbContextInterceptors (also part of AddInfrastructure)
    // checkSystemMode: false is only for what has to work in every mode of the system, i.e. migrating and seeding
    public static DbContextOptionsBuilder UseApplicationDbContextInterceptors(this DbContextOptionsBuilder options, IServiceProvider serviceProvider, bool checkSystemMode = true)
    {
        options.AddInterceptors(serviceProvider.GetRequiredService<AuditingInterceptor>());
        if (checkSystemMode) options.AddInterceptors(serviceProvider.GetRequiredService<SystemModeInterceptor>()); // after the other one, which can still change what is saved
        return options;
    }
}
