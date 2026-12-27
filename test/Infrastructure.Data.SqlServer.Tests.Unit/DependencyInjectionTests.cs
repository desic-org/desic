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
        context.GetService<IMigrationsAssembly>().Assembly.Should().BeSameAs(typeof(IAssemblyReference).Assembly);
        // only the auditing interceptor is attached: migrating and seeding work in every mode of the system
        context.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()!.Interceptors.Should().ContainSingle(x => x is SaveChangesInterceptor);
    }

    private static IServiceCollection NewServiceCollection(IConfiguration? configuration = null)
    {
        var result = new ServiceCollection();
        result.AddLogging();
        if (configuration != null) result.AddSingleton(configuration);
        return result;
    }

    private static IConfigurationRoot NewConfiguration(string? connection = null, string? connectionStringsSqlite = null)
    {
        var dictionary = new Dictionary<string, string?>
        {
            { $"{ConfigKeyInitializationSection}:Name", "Desic" } // required for options validation
        };
        if (connection != null) dictionary.Add("connection", connection);
        if (connectionStringsSqlite != null) dictionary.Add("ConnectionStrings:SqlServer", connectionStringsSqlite);
        return new ConfigurationBuilder().AddInMemoryCollection(dictionary).Build();
    }
}
