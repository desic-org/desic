using AwesomeAssertions;
using Desic.Infrastructure.Data.Providers;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace Desic.Infrastructure.Data.SqlServer.Tests.Unit;

public class ConfigurationExtensionsTests
{
    private const string PasswordApi = "Databases:Application:SqlServer:Api:Password";
    private const string PasswordInitialization = "Databases:Application:SqlServer:Initialization:Password";
    private const string PasswordMigrations = "Databases:Application:SqlServer:Migrations:Password";

    [Theory]
    [InlineData("Server=x;Database=y;User ID=api;Password=own")]
    [InlineData("Server=x;Database=y;Integrated Security=true")]
    [InlineData("Server=x;Database=y;Integrated Security=true;User ID=ignored")]
    [InlineData("Server=x;Database=y;Authentication=Active Directory Managed Identity;User ID=client-id")]
    public void GetSqlServerConnectionString_PasswordOrOtherWayToSignIn_UsedAsItIs(string connectionString)
    {
        var config = NewConfiguration(("ConnectionStrings:SqlServer", connectionString), (PasswordApi, "setting"));
        config.GetSqlServerConnectionString(ConnectionStringType.Api).Should().Be(connectionString);
    }

    [Theory]
    [InlineData("Server=x;Database=y;User ID=someone;Encrypt=Strict")]
    [InlineData("Server=x;Database=y;User ID=someone;Encrypt=Strict;Password=")]
    [InlineData("Server=x;Database=y;User ID=someone;Encrypt=Strict;Authentication=SqlPassword")]
    public void GetSqlServerConnectionString_UserWithoutPassword_PasswordOfSettingAdded(string connectionString)
    {
        const string password = "a;b'c\"d=e ]f";
        var config = NewConfiguration(("ConnectionStrings:SqlServer", connectionString), (PasswordApi, password));

        var result = new SqlConnectionStringBuilder(config.GetSqlServerConnectionString(ConnectionStringType.Api));

        (result.DataSource, result.InitialCatalog, result.UserID, result.Password, result.Encrypt).Should().Be(("x", "y", "someone", password, SqlConnectionEncryptOption.Strict));
    }

    [Theory]
    [InlineData(ConnectionStringType.Api, "ConnectionStrings:SqlServer", PasswordApi)]
    [InlineData(ConnectionStringType.Initialization, "ConnectionStrings:SqlServerInitialization", PasswordInitialization)]
    [InlineData(ConnectionStringType.Migrations, "ConnectionStrings:SqlServer", PasswordMigrations)]
    public void GetSqlServerConnectionString_EachType_HasItsOwnSettings(ConnectionStringType type, string connectionStringKey, string passwordKey)
    {
        (string, string)[] passwords = [(PasswordApi, PasswordApi), (PasswordInitialization, PasswordInitialization), (PasswordMigrations, PasswordMigrations)];
        var config = NewConfiguration([(connectionStringKey, "Server=x;User ID=someone"), .. passwords]);
        new SqlConnectionStringBuilder(config.GetSqlServerConnectionString(type)).Password.Should().Be(passwordKey);

        var act = () => NewConfiguration([(connectionStringKey, "Server=secret-server;User ID=secret-user"), .. passwords.Where(x => x.Item1 != passwordKey)]).GetSqlServerConnectionString(type);
        act.Should().Throw<InvalidOperationException>().Where(x => x.Message.Contains(connectionStringKey) && x.Message.Contains(passwordKey) && !x.Message.Contains("secret"));

        act = () => NewConfiguration(passwords).GetSqlServerConnectionString(type);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{connectionStringKey} is missing");
    }

    [Theory]
    [InlineData("Server=x;Database=y")] // nobody to sign in as
    [InlineData("Server=x;User ID=secret;Password=secret-1;secret-2=3")] // a password with a ; and a = that isn't between quotes
    [InlineData("Server=x;User ID=secret;Password=secret-1;secret-2")]
    [InlineData("Server=x;User ID=secret;Password=\"secret-1")]
    public void GetSqlServerConnectionString_NotValid_ErrorWithoutValues(string connectionString)
    {
        var config = NewConfiguration(("ConnectionStrings:SqlServer", connectionString), (PasswordApi, "secret"));

        var act = () => config.GetSqlServerConnectionString(ConnectionStringType.Api);

        act.Should().Throw<InvalidOperationException>().Where(x => x.Message.Contains("ConnectionStrings:SqlServer") && !x.ToString().Contains("secret"));
    }

    private static IConfigurationRoot NewConfiguration(params (string Key, string Value)[] settings)
        => new ConfigurationBuilder().AddInMemoryCollection(settings.ToDictionary(x => x.Key, x => (string?)x.Value)).Build();
}
