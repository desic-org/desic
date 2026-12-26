using AwesomeAssertions;
using Desic.Application.SystemStatuses;
using Desic.Application.Users;
using Desic.Application.Users.Register;
using Desic.Domain.Authorization;
using Desic.Domain.SystemStatuses;
using Desic.Domain.UserPermissions;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text;

namespace Desic.Api.Tests.Functional.Controllers.V1;

public class SystemStatusControllerTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    private const string RequestUri = "/v1/system-status";

    [Fact]
    public async Task Get_NeverChanged_OnlyTheModesAndWhetherTheCallerCanChangeIt()
    {
        // arrange
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().SystemStatuses.ExecuteDeleteAsync(TestContext.Current.CancellationToken);

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, RequestUri), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().Be("""{"mode":"Normal","minimumMode":"Normal","canChange":true}""");
    }

    [Fact]
    public async Task Update_EveryModeFromEveryMode_SavedAndInEveryAnswer()
    {
        foreach (var from in Enum.GetValues<SystemMode>())
        {
            foreach (var to in Enum.GetValues<SystemMode>())
            {
                await UpdateAndVerify(from, null);
                await UpdateAndVerify(to, $"from {from} to {to}");
            }
        }

        async Task UpdateAndVerify(SystemMode mode, string? message)
        {
            // act
            var updated = await Update(mode, message);
            var read = await HttpClient.SendAsyncAndReadResponseAsJson<SystemStatusModel>(request: new FluentHttpRequest(HttpMethod.Get, RequestUri), output: Output);

            // assert
            foreach (var response in new[] { updated, read })
            {
                response.StatusCode.Should().Be(HttpStatusCode.OK);
                response.Content.Should().BeEquivalentTo(new { Mode = mode, MinimumMode = SystemMode.Normal, Message = message, CanChange = true });
                response.Content.Modified!.By.Should().BeEquivalentTo(new { TestUsers.User01Active.Id, Name = TestUsers.User01Active.Username, Type = new { Name = "User" } });
                response.Message.Headers.GetValues("System-Mode").Should().Equal(mode.ToString()); // also of the answer to the change itself
            }
        }
    }

    // someone without the permission doesn't get to know who changed it
    [Fact]
    public async Task Get_WithoutPermission_MessageButNotByWhom()
    {
        // arrange
        await Update(SystemMode.Down, "Back at 14:00");
        var token = await Register("without-permission", SystemMode.Down);

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, RequestUri).SetAuthorizationHeader("Bearer", token), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().Be("""{"mode":"Down","minimumMode":"Normal","message":"Back at 14:00","canChange":false}""");
    }

    // the only permission that is needed, also while it is down
    [Fact]
    public async Task Update_OnlyWithThisPermission_CanSwitchBackWhileDown()
    {
        // arrange
        var token = await Register("only-this-permission", SystemMode.Down, Permissions.System.ManageMode);

        // act
        var response = await Update(SystemMode.Normal, null, token);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Mode.Should().Be(SystemMode.Normal);
    }

    // in every mode, and nothing changes
    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized, null)] // not signed in
    [InlineData("unknown", HttpStatusCode.Forbidden, "urn:problem-type:user-not-registered")]
    [InlineData(TestTokens.SubjectInactiveUser, HttpStatusCode.Forbidden, "urn:problem-type:user-not-active")]
    [InlineData(TestTokens.SubjectDeletedUser, HttpStatusCode.Forbidden, "urn:problem-type:user-not-active")]
    [InlineData("every-other-permission", HttpStatusCode.Forbidden, "urn:problem-type:permission-required")]
    public async Task Update_CallerWhoMayNot_RefusedAndNothingChanged(string? subject, HttpStatusCode expectedStatusCode, string? expectedType)
    {
        // arrange
        if (subject == "every-other-permission") await Register(subject, SystemMode.Normal, [.. Permissions.All.Except([Permissions.System.ManageMode])]);

        foreach (var mode in Enum.GetValues<SystemMode>())
        {
            await Update(mode, "unchanged");
            foreach (var to in Enum.GetValues<SystemMode>())
            {
                // act
                var request = NewUpdate($$"""{"mode":"{{to}}","message":"changed"}""");
                if (subject != null) request.SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
                else request.SetAuthorizationHeader("Bearer", "not-a-token");
                var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: request, output: Output);

                // assert
                response.StatusCode.Should().Be(expectedStatusCode);
                if (expectedType != null) response.Content!.Type.Should().Be(expectedType);
                (await GetSaved()).Should().BeEquivalentTo(new { Mode = mode, Message = "unchanged" });
            }
        }
    }

    [Theory]
    [InlineData("""{"mode":"Closed"}""", null)]
    [InlineData("""{"mode":3}""", "Mode")]
    [InlineData("""{"mode":"-1"}""", "Mode")]
    [InlineData("""{"message":"without a mode"}""", null)]
    [InlineData("""{"mode":null}""", null)]
    [InlineData("""{"mode":"Down","message":"two\nlines"}""", "Message")]
    [InlineData("""{"mode":"Down","message":"ends with one\n"}""", "Message")]
    [InlineData("""{"mode":"Down","message":"a\u001bb"}""", "Message")]
    public async Task Update_InvalidValue_Status400AndNothingChanged(string body, string? expectedKey)
    {
        // arrange
        await Update(SystemMode.Normal, "unchanged");

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ValidationProblemDetails>(request: NewUpdate(body), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        if (expectedKey != null) response.Content!.Errors.Keys.Should().Equal(expectedKey);
        (await GetSaved()).Should().BeEquivalentTo(new { Mode = SystemMode.Normal, Message = "unchanged" });
    }

    [Fact]
    public async Task Update_LongestMessage_SavedAndLongerOneRefused()
    {
        // arrange
        var longest = new string('é', SystemStatus.MaxLengthMessage);

        // act
        var saved = await Update(SystemMode.ReadOnly, longest);
        var tooLong = await HttpClient.SendAsyncAndReadResponseAsJson<ValidationProblemDetails>(request: NewUpdate($$"""{"mode":"Normal","message":"{{longest}}x"}"""), output: Output);

        // assert
        saved.Content!.Message.Should().Be(longest);
        tooLong.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        tooLong.Content!.Errors.Keys.Should().Equal("Message");
        (await GetSaved()).Should().BeEquivalentTo(new { Mode = SystemMode.ReadOnly, Message = longest });
    }

    #region helpers
    private async Task<SystemStatus> GetSaved()
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().SystemStatuses.SingleAsync(TestContext.Current.CancellationToken);
    }

    private static FluentHttpRequest NewUpdate(string body)
    {
        var request = new FluentHttpRequest(HttpMethod.Put, RequestUri);
        request.HttpRequestMessage.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return request;
    }

    // returns the access token of a new user with these permissions, with the system in the given mode afterwards
    private async Task<string> Register(string subject, SystemMode mode, params string[] permissions)
    {
        var before = await HttpClient.SendAsyncAndReadResponseAsJson<SystemStatusModel>(request: new FluentHttpRequest(HttpMethod.Get, RequestUri), output: Output);
        await Update(SystemMode.Normal, before.Content!.Message);
        var token = TestTokens.Create(subject: subject);
        var request = new FluentHttpRequest(HttpMethod.Post, "/v1/me").SetJsonContent(new RegisterUser { Username = subject }).SetAuthorizationHeader("Bearer", token);
        var user = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: request, output: Output);
        user.StatusCode.Should().Be(HttpStatusCode.Created);
        await using (var scope = Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.UserPermissions.AddRange(permissions.Select(x => new UserPermission { Id = context.CreateSequentialGuid(), UserId = user.Content!.Id, Permission = x }));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
        await Update(mode, before.Content.Message);
        return token;
    }

    private async Task<ObjectHttpResponse<SystemStatusModel>> Update(SystemMode mode, string? message, string? token = null)
    {
        var request = new FluentHttpRequest(HttpMethod.Put, RequestUri).SetJsonContent(new { mode, message });
        if (token != null) request.SetAuthorizationHeader("Bearer", token);
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<SystemStatusModel>(request: request, output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return response;
    }
    #endregion
}
