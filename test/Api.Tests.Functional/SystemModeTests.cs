using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.Common;
using Desic.Application.Roles.Create;
using Desic.Application.Roles.Update;
using Desic.Application.Users.Preferences;
using Desic.Domain.SystemStatuses;
using Desic.Domain.UserAppearances;
using Desic.Infrastructure.Data;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net;

namespace Desic.Api.Tests.Functional;

public class SystemModeTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    private const string Message = "Back at 14:00";

    [Fact]
    public async Task Change_WhileReadOnly_Status403WithTypeAndMessageAndNothingSaved()
    {
        // arrange
        const string roleName = "refused";
        await SetMode(SystemMode.ReadOnly);

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: new FluentHttpRequest(HttpMethod.Post, "/v1/roles").SetJsonContent(new CreateRole { Name = roleName }), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content.Should().BeEquivalentTo(new { Status = 403, Type = "urn:problem-type:read-only", Title = "The system is read-only, so nothing can be changed at the moment.", Detail = Message });
        (await Query(x => x.Roles.AnyAsync(r => r.Name == roleName, TestContext.Current.CancellationToken))).Should().BeFalse();
        Services.GetFakeLogCollector().GetSnapshot().Should().ContainSingle(x => x.Id.Id == LogEvents.RequestRefusedByMode)
            .Which.Message.Should().Be("Request POST /v1/roles refused, because the mode of the system is ReadOnly");
        Services.GetFakeLogCollector().GetSnapshot().Should().NotContain(x => x.Level >= LogLevel.Error && x.Category == typeof(GlobalExceptionHandler).FullName);
    }

    [Fact]
    public async Task ChangeOfPreferencesAndReading_WhileReadOnly_Succeed()
    {
        // arrange
        await SetMode(SystemMode.ReadOnly);

        // act
        var appearance = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Put, "/v1/me/preferences/appearance").SetJsonContent(new UserAppearanceModel { MainColor = MainColor.Teal, Theme = Theme.Dark }), output: Output);
        var people = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, "/v1/people"), output: Output);

        // assert
        appearance.StatusCode.Should().Be(HttpStatusCode.NoContent);
        people.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Change_SeveralAtTheSameMoment_AllSucceed() // with sqlite many were a 500 ("database is locked") when a save had no transaction from its start
    {
        // arrange
        var roles = new List<(Guid Id, string? Version)>();
        for (var i = 0; i < 6; i++)
        {
            using var response = await HttpClient.SendAsync(new FluentHttpRequest(HttpMethod.Post, "/v1/roles").SetJsonContent(new CreateRole { Name = $"same-moment-{i}" }).HttpRequestMessage, TestContext.Current.CancellationToken);
            roles.Add((Guid.Parse(response.Headers.GetValues(Headers.Keys.EntityId).Single()), response.Headers.ETag?.ToString()));
        }

        for (var round = 0; round < 20; round++)
        {
            // act
            var responses = await Task.WhenAll(roles.Select((role, i) => HttpClient.SendAsync(new FluentHttpRequest(HttpMethod.Put, $"/v1/roles/{role.Id}")
                .SetJsonContent(new UpdateRole { Name = $"same-moment-{i}-{round}" }).AddHeader(Headers.Keys.IfMatch, role.Version).HttpRequestMessage, TestContext.Current.CancellationToken)));

            // assert
            responses.Should().AllSatisfy(x => x.StatusCode.Should().Be(HttpStatusCode.OK));
            roles = [.. roles.Zip(responses, (role, response) => (role.Id, response.Headers.ETag?.ToString()))];
        }
    }

    private async Task SetMode(SystemMode mode, string? message = Message)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.SystemStatuses.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        context.SystemStatuses.Add(new SystemStatus { Id = SystemStatus.SingleId, Mode = mode, Message = message });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<T> Query<T>(Func<ApplicationDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }
}
