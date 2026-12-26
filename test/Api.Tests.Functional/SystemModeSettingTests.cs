using AwesomeAssertions;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Desic.Api.Tests.Functional;

// the mode in the configuration, while there is no database
public sealed class SystemModeSettingTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory = new();

    [Theory]
    [InlineData(null, "Normal", LogLevel.Information)]
    [InlineData("Normal", "Normal", LogLevel.Information)]
    [InlineData("ReadOnly", "ReadOnly", LogLevel.Warning)]
    [InlineData("Down", "Down", LogLevel.Warning)]
    [InlineData("down", "Down", LogLevel.Warning)]
    public void Start_AnyMode_LoggedAndWarningUnlessNormal(string? setting, string expected, LogLevel expectedLevel)
    {
        // act
        var log = NewFactory(setting == null ? [] : [("SystemStatus:Mode", setting)]).Services.GetFakeLogCollector();

        // assert
        var record = log.GetSnapshot().Should().ContainSingle(x => x.Message.StartsWith("Startup settings: ", StringComparison.Ordinal)).Which;
        record.Message.Should().StartWith($"Startup settings: system mode {expected}, ");
        record.Level.Should().Be(expectedLevel);
    }

    [Theory]
    [InlineData("SystemStatus:Mode", "3")]
    [InlineData("SystemStatus:Mode", "-1")]
    [InlineData("SystemStatus:Message", "two\nlines")]
    public void Start_InvalidSetting_Fails(string key, string value)
    {
        var act = () => NewFactory((key, value)).Services;
        act.Should().Throw<OptionsValidationException>().WithMessage($"{key} has to be *");
    }

    [Fact]
    public void Start_MisspelledMode_Fails()
    {
        var act = () => NewFactory(("SystemStatus:Mode", "Readonyl")).Services;
        act.Should().Throw<InvalidOperationException>().WithMessage("*'Readonyl'*SystemStatus:Mode*");
    }

    public void Dispose() => _factory.Dispose();

    private WebApplicationFactory<Program> NewFactory(params (string Key, string Value)[] settings)
        => _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production"); // only appsettings.json and the settings below (no development settings or user secrets)
            foreach (var (key, value) in TestTokens.Configuration) builder.UseSetting(key, value); // startup requires authentication settings
            builder.UseSetting("DbProvider", "Sqlite");
            builder.UseSetting("ConnectionStrings:Sqlite", $"Data Source={Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}", "missing.db")}"); // the folder doesn't exist
            foreach (var (key, value) in settings) builder.UseSetting(key, value);
            builder.ConfigureTestServices(services => services.AddFakeLogging());
        });
}
