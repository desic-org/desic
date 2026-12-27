using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Infrastructure.Data.Sqlite.Tests.Unit;

public class DependencyInjectionTests
{
    public const string ConnectionString = "Filename=:memory:";

    [Theory]
    [InlineData(ConnectionString, null, null)]
    [InlineData(null, ConnectionString, null)]
    [InlineData(null, null, ConnectionString)]
    public void AddSqliteInfrastructure_ToServiceCollectionWihtSpecifiedConnectionString_RegistersExpectedServices(string? explicitConnectionString, string? configConnection, string? configConnectionStringsSqlite)
    {
        // arrange
        var configuration = NewConfiguration(connection: configConnection, connectionStringsSqlite: configConnectionStringsSqlite);
        var serviceCollection = NewServiceCollection(configuration: configuration);

        // act
        serviceCollection.AddSqliteInfrastructure(config: configuration, connectionString: explicitConnectionString);

        // assert
        // currently no use of mediator in the assembly
        // assert ApplicationDbContext is registered correctly
        var serviceProvider = serviceCollection.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();
        using var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.Database.GetConnectionString().Should().Be(ConnectionString);
        context.GetService<IMigrationsAssembly>().Assembly.Should().BeSameAs(typeof(IAssemblyReference).Assembly);
        // only the auditing interceptor is attached: migrating and seeding work in every mode of the system
        context.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()!.Interceptors.Should().ContainSingle(x => x is SaveChangesInterceptor);
    }

    private static IServiceCollection NewServiceCollection(IConfiguration? configuration = null)
    {
        var result = new ServiceCollection();
        if (configuration != null) result.AddSingleton(configuration);
        return result;
    }

    private static IConfigurationRoot NewConfiguration(string? connection = null, string? connectionStringsSqlite = null)
    {
        var dictionary = new Dictionary<string, string?>();
        if (connection != null) dictionary.Add("connection", connection);
        if (connectionStringsSqlite != null) dictionary.Add("ConnectionStrings:Sqlite", connectionStringsSqlite);
        return new ConfigurationBuilder().AddInMemoryCollection(dictionary).Build();
    }
}
