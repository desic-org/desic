using AwesomeAssertions;
using Desic.Application.Users;
using Desic.Application.Users.Register;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using System.Net;

namespace Desic.Api.Tests.Functional.Controllers.V1;

public class MeControllerTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output, authenticated: false), IClassFixture<SeededAppDatabase>
{
    private const string RequestUri = "/v1/me";

    [Fact]
    public async Task Register_ValidRequest_Status201WithUserCreatedByItselfAndRelativeLocation()
    {
        // arrange
        const string username = "register-valid";

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: NewRequest("valid-subject", username), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Content.Should().NotBeNull();
        response.Content.Username.Should().Be(username);
        response.Content.PersonId.Should().NotBeEmpty();
        response.Content.DisplayName.Should().BeNull(); // the new person is empty
        response.Content.Created.By.Id.Should().Be(response.Content.Id);
        response.Content.Created.By.Name.Should().Be(username);
        response.Content.Created.By.Type.Key.Should().Be(User.ClassEntityType.Key);
        response.Message.Headers.Location!.OriginalString.Should().Be("/v1/me"); // which new users can read, unlike /v1/users/{id}
    }

    [Fact]
    public async Task Get_UserWithDisplayName_Status200WithPersonIdAndDisplayName()
    {
        // arrange
        var request = new FluentHttpRequest(HttpMethod.Get, RequestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: TestTokens.SubjectActiveUser));

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().NotBeNull();
        response.Content.PersonId.Should().Be(TestUsers.User01Active.PersonId);
        response.Content.DisplayName.Should().Be("Predefined User 1");
    }

    [Fact]
    public async Task Get_AfterRegistering_Status200AndRegisteredUserReturned()
    {
        // arrange
        const string subject = "get-subject";
        var registered = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: NewRequest(subject, "register-get"), output: Output);
        var request = new FluentHttpRequest(HttpMethod.Get, RequestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().NotBeNull();
        response.Content.Id.Should().Be(registered.Content!.Id);
    }

    [Theory]
    [InlineData(TestTokens.SubjectInactiveUser)]
    [InlineData(TestTokens.SubjectDeletedUser)]
    public async Task Register_LoginOfDisabledOrDeletedUser_Status409(string subject)
        => (await HttpClient.SendAsyncAndReadResponseAsString(request: NewRequest(subject, $"register-{subject}"), output: Output)).StatusCode.Should().Be(HttpStatusCode.Conflict);

    [Fact]
    public async Task Register_SameLoginTwice_Status409()
    {
        // arrange
        const string subject = "twice-subject";
        (await HttpClient.SendAsyncAndReadResponseAsString(request: NewRequest(subject, "register-first"), output: Output)).StatusCode.Should().Be(HttpStatusCode.Created);

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: NewRequest(subject, "register-second"), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Register_UsernameExists_Status409()
        => (await HttpClient.SendAsyncAndReadResponseAsString(request: NewRequest("username-exists-subject", TestUsers.User01Active.Username), output: Output)).StatusCode.Should().Be(HttpStatusCode.Conflict);

    [Fact]
    public async Task Register_InvalidUsername_Status400()
    {
        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ValidationProblemDetails>(request: NewRequest("invalid-username-subject", "invalid username"), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Should().NotBeNull();
        response.Content.Errors.Should().ContainKey(nameof(RegisterUser.Username)); // keyed as in the request body
    }

    [Fact]
    public async Task Register_NoToken_Status401()
    {
        // arrange
        var request = new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new RegisterUser { Username = "register-no-token" });

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private static FluentHttpRequest NewRequest(string subject, string username)
        => new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new RegisterUser { Username = username }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
}
