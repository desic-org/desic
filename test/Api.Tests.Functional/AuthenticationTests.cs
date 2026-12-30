using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.Users.Preferences.UpdateAppearance;
using Desic.Application.Users.Preferences.UpdateList;
using Desic.Domain.UserAppearances;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Security.Cryptography;

namespace Desic.Api.Tests.Functional;

public class AuthenticationTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output, authenticated: false), IClassFixture<SeededAppDatabase>
{
    private const string RequestUri = "/v1/entity-types";

    [Theory]
    [InlineData(RequestUri)]
    [InlineData("/v1/me/username-suggestion")]
    [InlineData("/v1/does-not-exist")] // unknown routes are not revealed either
    public async Task Request_NoToken_Status401WithProblemDetails(string requestUri)
    {
        // arrange
        var request = new FluentHttpRequest(HttpMethod.Get, requestUri);

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Should().NotBeNull();
        response.Content.Status.Should().Be((int)HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Request_ValidToken_Status200Ok() => (await SendWithToken(TestTokens.Create())).Should().Be(HttpStatusCode.OK);

    [Fact]
    public async Task Request_TokenForAnotherAudience_Status401() => (await SendWithToken(TestTokens.Create(audience: "another-api"))).Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Request_TokenFromAnotherIssuer_Status401() => (await SendWithToken(TestTokens.Create(issuer: "https://another-issuer.test/"))).Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Request_ExpiredToken_Status401() => (await SendWithToken(TestTokens.Create(expires: DateTime.UtcNow.AddMinutes(-10)))).Should().Be(HttpStatusCode.Unauthorized); // beyond the default 5 minute clock skew

    [Fact]
    public async Task Request_TokenSignedWithAnotherKey_Status401() => (await SendWithToken(TestTokens.Create(key: RandomNumberGenerator.GetBytes(32)))).Should().Be(HttpStatusCode.Unauthorized);

    [Theory]
    [InlineData(RequestUri, "not-registered", ProblemTypes.UserNotRegistered)]
    [InlineData(RequestUri, TestTokens.SubjectInactiveUser, ProblemTypes.UserNotActive)]
    [InlineData(RequestUri, TestTokens.SubjectDeletedUser, ProblemTypes.UserNotActive)]
    [InlineData("/v1/me/access", "not-registered", ProblemTypes.UserNotRegistered)]
    [InlineData("/v1/me/access", TestTokens.SubjectInactiveUser, ProblemTypes.UserNotActive)]
    [InlineData("/v1/me/access", TestTokens.SubjectDeletedUser, ProblemTypes.UserNotActive)]
    public async Task Request_ValidTokenWithoutActiveUser_Status403WithProblemType(string requestUri, string subject, string expectedProblemType)
    {
        // arrange
        var request = new FluentHttpRequest(HttpMethod.Get, requestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content.Should().NotBeNull();
        response.Content.Status.Should().Be((int)HttpStatusCode.Forbidden);
        response.Content.Type.Should().Be(expectedProblemType);
    }

    [Theory]
    [InlineData("not-registered", ProblemTypes.UserNotRegistered)]
    [InlineData(TestTokens.SubjectInactiveUser, ProblemTypes.UserNotActive)]
    [InlineData(TestTokens.SubjectDeletedUser, ProblemTypes.UserNotActive)]
    public async Task ChangePreferences_ValidTokenWithoutActiveUser_Status403WithProblemType(string subject, string expectedProblemType)
    {
        FluentHttpRequest[] requests =
        [
            new FluentHttpRequest(HttpMethod.Put, "/v1/me/preferences/appearance").SetJsonContent(new UpdateUserAppearance { MainColor = MainColor.Teal, Theme = Theme.Dark }),
            new FluentHttpRequest(HttpMethod.Put, "/v1/me/preferences/lists/people").SetJsonContent(new UpdateUserListPreference { AddedColumns = [], HiddenColumns = [] }),
            new FluentHttpRequest(HttpMethod.Delete, "/v1/me/preferences"),
        ];
        foreach (var request in requests)
        {
            var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: request.SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject)), output: Output);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            response.Content!.Type.Should().Be(expectedProblemType);
        }
    }

    [Theory]
    [InlineData(null)] // no subject claim
    [InlineData(" ")]
    public async Task Request_ValidTokenWithoutSubject_Status403WithProblemDetails(string? subject)
    {
        // arrange
        var request = new FluentHttpRequest(HttpMethod.Get, RequestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content.Should().NotBeNull();
        response.Content.Status.Should().Be((int)HttpStatusCode.Forbidden);
        response.Content.Detail.Should().Be("The access token does not identify a user");
        response.Content.Type.Should().NotBe(ProblemTypes.UserNotRegistered); // registering would not help
    }

    private async Task<HttpStatusCode> SendWithToken(string token)
    {
        var request = new FluentHttpRequest(HttpMethod.Get, RequestUri).SetAuthorizationHeader("Bearer", token);
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output);
        return response.StatusCode;
    }
}
