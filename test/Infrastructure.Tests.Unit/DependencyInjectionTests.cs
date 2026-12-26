using AwesomeAssertions;
using Desic.Application.CldrLocales;
using Desic.Application.Common.Interfaces;
using Desic.Application.SystemStatuses;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.EntityTypes;
using Desic.Infrastructure.Data.IanaTimeZones;
using Desic.Infrastructure.Data.Interceptors;
using Desic.Infrastructure.Data.Iso3166Countries;
using Desic.Infrastructure.Data.Labels;
using Desic.Infrastructure.Data.Resources;
using Desic.Infrastructure.Data.Roles;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Infrastructure.Data.UserRoles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Desic.Infrastructure.Tests.Unit;

public class DependencyInjectionTests
{
    [Fact]
    public void AddInfrastructure_ToServiceCollection_RegistersExpectedServices()
    {
        // arrange
        var serviceCollection = NewServiceCollection();

        // act
        serviceCollection.AddInfrastructure();

        // assert
        serviceCollection.SingleOrDefault(d => d.ServiceType == typeof(IApplicationDbContext)).Should().NotBeNull();
        // the services the ApplicationDbContext interceptors depend on
        serviceCollection.SingleOrDefault(d => d.ServiceType == typeof(AuditingInterceptor)).Should().NotBeNull();
        serviceCollection.Should().ContainSingle(d => d.ServiceType == typeof(SystemModeInterceptor)).Which.Lifetime.Should().Be(ServiceLifetime.Scoped); // has the state of one save
        serviceCollection.Should().ContainSingle(d => d.ServiceType == typeof(SystemStatusAccessor)).Which.Lifetime.Should().Be(ServiceLifetime.Scoped); // of one request
        serviceCollection.SingleOrDefault(d => d.ServiceType == typeof(ICurrentActor)).Should().NotBeNull();
        serviceCollection.SingleOrDefault(d => d.ServiceType == typeof(TimeProvider)).Should().NotBeNull();
        serviceCollection.Should().ContainSingle(d => d.ServiceType == typeof(ICldrLocales)).Which.Lifetime.Should().Be(ServiceLifetime.Singleton); // reads its files only once
        // the seeders run by EF Core seeding
        serviceCollection.Should().Contain(d => d.ServiceType == typeof(CsvResourceReader) && d.Lifetime == ServiceLifetime.Singleton);
        foreach (var type in new[] { typeof(AdministratorSeeder), typeof(ApplicationDatabaseSeeder), typeof(EntityTypesSeeder), typeof(IanaTimeZonesSeeder), typeof(Iso3166CountriesSeeder), typeof(LabelsSeeder), typeof(RolesSeeder) })
        {
            serviceCollection.Should().ContainSingle(d => d.ServiceType == type).Which.Lifetime.Should().Be(ServiceLifetime.Scoped);
        }
        // the test data seeders are not part of the infrastructure (see Infrastructure.Data.TestData)
        serviceCollection.Should().NotContain(d => d.ServiceType == typeof(IApplicationDatabaseTestDataSeeder) || d.ServiceType == typeof(TestUsersSeeder));
        // at least one IOptions is registered
        var serviceProvider = serviceCollection.BuildServiceProvider(); // can't validate IOptions<T> until service provider is built
        serviceProvider.GetService<IOptions<SeedApplicationDatabaseOptions>>().Should().NotBeNull();
    }

    private static IServiceCollection NewServiceCollection()
    {
        var result = new ServiceCollection();
        result.AddSingleton<IConfiguration>(NewConfiguration());
        return result;
    }

    private static IConfigurationRoot NewConfiguration()
    {
        return new ConfigurationBuilder().AddInMemoryCollection([]).Build();
    }
}
