using AwesomeAssertions;
using Desic.Infrastructure.Data;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Api.Tests.Functional;

// the api's own registration, which the other functional tests replace with one for their test database (no connection is opened here)
public sealed class DbContextRegistrationTests : IDisposable
{
    private const string ConnectionStringSqlite = "Data Source=registration-test.db";
    private const string ConnectionStringSqlServer = "Server=registration-test;Database=Desic;User ID=api";

    private const string PasswordKey = "Databases:Application:SqlServer:Api:Password";

    private readonly WebApplicationFactory<Program> _factory = new();

    [Fact]
    public void ApplicationDbContext_Sqlite_UsesSqliteConnectionString()
    {
        // arrange
        using var scope = CreateScope(("DbProvider", "Sqlite"));

        // act
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // assert
        context.Database.IsSqlite().Should().BeTrue();
        context.Database.GetConnectionString().Should().Be(ConnectionStringSqlite);
    }

    [Fact]
    public void ApplicationDbContext_SqlServer_PasswordOfApiUserAdded()
    {
        // arrange
        const string password = "api-password";
        using var scope = CreateScope(("DbProvider", "SqlServer"), (PasswordKey, password), ("Databases:Application:SqlServer:Migrations:Password", "other"));

        // act
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // assert
        context.Database.IsSqlServer().Should().BeTrue();
        var connection = new SqlConnectionStringBuilder(context.Database.GetConnectionString());
        connection.DataSource.Should().Be("registration-test");
        connection.InitialCatalog.Should().Be("Desic");
        connection.UserID.Should().Be("api");
        connection.Password.Should().Be(password);
    }

    [Fact]
    public void ApplicationDbContext_SqlServerWithoutPassword_Throws()
    {
        // arrange
        using var scope = CreateScope(("DbProvider", "SqlServer"), (PasswordKey, "")); // empty, because the environment can have one (the workflow sets it for all tests)

        // act
        var act = () => scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // assert
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{PasswordKey}*");
    }

    [Fact]
    public void ApplicationDbContext_UnsupportedDbProvider_Throws()
    {
        // arrange
        using var scope = CreateScope(("DbProvider", "Unsupported"));

        // act
        var act = () => scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // assert
        act.Should().Throw<NotSupportedException>().WithMessage("*Unsupported");
    }

    [Theory]
    [InlineData(null, false)] // sensitive data must not be logged by default
    [InlineData("false", false)]
    [InlineData("true", true)]
    public void ApplicationDbContext_EnableSensitiveDataLogging_OnlyWhenConfigured(string? configured, bool expected)
    {
        // arrange
        (string, string)[] settings = configured == null ? [] : [("Databases:Application:EnableSensitiveDataLogging", configured)];
        using var scope = CreateScope([("DbProvider", "Sqlite"), .. settings]);

        // act
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<ApplicationDbContext>>();

        // assert
        options.GetExtension<CoreOptionsExtension>().IsSensitiveDataLoggingEnabled.Should().Be(expected);
    }

    [Theory]
    [InlineData("Sqlite")]
    [InlineData("SqlServer")]
    public void ApplicationDbContext_AnyProvider_ModeOfTheSystemCheckedWhenSaving(string dbProvider) // the DbUpdater doesn't, see the DependencyInjectionTests of both providers
    {
        // arrange
        using var scope = CreateScope(("DbProvider", dbProvider), (PasswordKey, "api-password"));

        // act
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<ApplicationDbContext>>();

        // assert
        options.GetExtension<CoreOptionsExtension>().Interceptors!.Select(x => x.GetType().Name).Should().Contain("SystemModeInterceptor");
    }

    public void Dispose() => _factory.Dispose();

    private IServiceScope CreateScope(params (string Key, string Value)[] settings)
        => _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production"); // only appsettings.json and the settings below (no development settings or user secrets)
            foreach (var (key, value) in TestTokens.Configuration) builder.UseSetting(key, value); // startup requires authentication settings
            builder.UseSetting("ConnectionStrings:Sqlite", ConnectionStringSqlite);
            builder.UseSetting("ConnectionStrings:SqlServer", ConnectionStringSqlServer);
            foreach (var (key, value) in settings) builder.UseSetting(key, value);
        }).Services.CreateScope();
}
