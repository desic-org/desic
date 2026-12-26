using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Desic.Infrastructure.Data.SqlServer.Tests.Unit;

public class DependencyInjectionTests
{
    public const string ConfigKeyInitializationSection = $"{ApplicationDatabaseConfigKeys.Section}:SqlServer:Initialization";
    public const string ConnectionString = "Data Source=none;Integrated Security=True;";

    [Theory]
    [InlineData(ConnectionString, null, null)]
    [InlineData(null, ConnectionString, null)]
    [InlineData(null, null, ConnectionString)]
    public void AddSqlServerInfrastructure_ToServiceCollectionWihtSpecifiedConnectionString_RegistersExpectedServices(string? explicitConnectionString, string? configConnection, string? configConnectionStringsSqlite)
    {
        // arrange
        var configuration = NewConfiguration(connection: configConnection, connectionStringsSqlite: configConnectionStringsSqlite);
        var serviceCollection = NewServiceCollection(configuration: configuration);

        // act
        serviceCollection.AddSqlServerInfrastructure(config: configuration, connectionString: explicitConnectionString);

        // assert
        // service provider items
        var serviceProvider = serviceCollection.BuildServiceProvider();
        serviceProvider.GetService<IOptions<InitializeApplicationDatabaseOptions>>().Should().NotBeNull();
        // assert ApplicationDbContext is registered correctly
        using var scope = serviceProvider.CreateScope();
        scope.ServiceProvider.GetService<ApplicationDatabaseInitializer>().Should().NotBeNull();
        using var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.Database.GetConnectionString().Should().StartWith(ConnectionString); // ef core adds some things to the connection string
        // only the auditing interceptor is attached: migrating and seeding work in every mode of the system
        context.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()!.Interceptors.Should().ContainSingle(x => x is SaveChangesInterceptor);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void AddSqlServerInfrastructure_SpecifiedMigrationsEnabled_RegistersExpectedMigrationsAssembly(bool? migrationsEnabled)
    {
        // arrange
        var expectedMigrationsEnabled = migrationsEnabled ?? true;
        // if migrations assembly isn't explicitly set, ef core assumes it is the same assembly as the target DbContext
        var expectedMigrationsAssembly = expectedMigrationsEnabled ? typeof(IAssemblyReference).Assembly : typeof(ApplicationDbContext).Assembly;
        var configuration = NewConfiguration(migrationsEnabled: migrationsEnabled);
        var serviceCollection = NewServiceCollection(configuration: configuration);

        // act
        serviceCollection.AddSqlServerInfrastructure(config: configuration, connectionString: ConnectionString);

        // assert
        var serviceProvider = serviceCollection.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();
        using var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.GetService<IMigrationsAssembly>()?.Assembly?.FullName.Should().Be(expectedMigrationsAssembly?.FullName);
    }

    private static IServiceCollection NewServiceCollection(IConfiguration? configuration = null)
    {
        var result = new ServiceCollection();
        result.AddLogging();
        if (configuration != null) result.AddSingleton(configuration);
        return result;
    }

    private static IConfigurationRoot NewConfiguration(string? connection = null, string? connectionStringsSqlite = null, bool? migrationsEnabled = null, bool? seedingEnabled = null)
    {
        var dictionary = new Dictionary<string, string?>
        {
            { $"{ConfigKeyInitializationSection}:Name", "Desic" } // required for options validation
        };
        if (connection != null) dictionary.Add("connection", connection);
        if (connectionStringsSqlite != null) dictionary.Add("ConnectionStrings:SqlServer", connectionStringsSqlite);
        if (migrationsEnabled.HasValue) dictionary.Add(ApplicationDatabaseConfigKeys.MigrationsEnabled, $"{migrationsEnabled}");
        if (seedingEnabled.HasValue) dictionary.Add(ApplicationDatabaseConfigKeys.SeedingEnabled, $"{seedingEnabled}");
        return new ConfigurationBuilder().AddInMemoryCollection(dictionary).Build();
    }
}
