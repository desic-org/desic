using AwesomeAssertions;
using Desic.Api.HealthChecks;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net;
using System.Text.Json.Nodes;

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

    // there is no database: without this an orchestrator would restart the api again and again while the database is restored
    [Theory]
    [InlineData("Down", 200, 503, "Down")]
    [InlineData("ReadOnly", 503, 500, null)]
    [InlineData(null, 503, 500, null)]
    public async Task Request_WithoutDatabase_OnlyHealthyAndRefusedWithMessageWhenDown(string? setting, int expectedReady, int expectedOther, string? expectedHeader)
    {
        // arrange
        (string, string)[] settings = setting == null ? [] : [("SystemStatus:Mode", setting), ("SystemStatus:Message", "Back at 14:00")];
        var factory = NewFactory(settings);
        using var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var startup = factory.Services.GetRequiredService<StartupHealthCheck>();
        for (var i = 0; !startup.StartupCompleted && i < 200; i++) await Task.Delay(50, TestContext.Current.CancellationToken); // also decides whether it is ready
        startup.StartupCompleted.Should().BeTrue();

        // act
        var ready = await Get("/v1/healthz/ready", authenticated: false);
        var live = await Get("/v1/healthz/live", authenticated: false);
        var notSignedIn = await Get("/v1/me", authenticated: false);
        var me = await Get("/v1/me", authenticated: true);
        var status = await Get("/v1/system-status", authenticated: true);

        // assert
        ((int)ready.StatusCode).Should().Be(expectedReady);
        live.StatusCode.Should().Be(HttpStatusCode.OK);
        notSignedIn.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        ((int)me.StatusCode).Should().Be(expectedOther);
        status.StatusCode.Should().Be(HttpStatusCode.InternalServerError); // the user can't be looked up
        foreach (var response in new[] { me, status }) response.Header.Should().Be(expectedHeader); // the frontend only needs this
        if (setting == "Down") JsonNode.Parse(me.Content)!["detail"]!.GetValue<string>().Should().Be("Back at 14:00");

        async Task<(HttpStatusCode StatusCode, string Content, string? Header)> Get(string uri, bool authenticated)
        {
            var request = new FluentHttpRequest(HttpMethod.Get, uri);
            if (authenticated) request.SetAuthorizationHeader("Bearer", TestTokens.Create());
            using var response = await httpClient.SendAsync(request.HttpRequestMessage, TestContext.Current.CancellationToken);
            return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), response.Headers.TryGetValues("System-Mode", out var values) ? values.Single() : null);
        }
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
