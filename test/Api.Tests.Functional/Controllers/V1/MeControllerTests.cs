using AwesomeAssertions;
using Desic.Application.Users;
using Desic.Application.Users.Register;
using Desic.Domain.People;
using Desic.Domain.Users;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
    public async Task Register_TokenWithProfileClaims_PersonAndRowsFilledAndDisplayNameInMe()
    {
        // arrange
        var subject = NewSubject();
        var claims = new Dictionary<string, object>
        {
            ["name"] = "Ann Smith",
            ["given_name"] = "Ann",
            ["family_name"] = "Smith",
            ["locale"] = "en_GB", // the underscore is normalized
            ["zoneinfo"] = "Europe/London",
            ["email"] = "ann@example.com",
            ["email_verified"] = true, // a json boolean
            ["phone_number"] = "+1 (555) 010-0100",
            ["phone_number_verified"] = "true", // a string, as dotnet user-jwts creates it
        };

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: NewRequest(subject, "register-profile", claims), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Content.Should().NotBeNull();
        response.Content.DisplayName.Should().Be("Ann Smith");
        var me = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: new FluentHttpRequest(HttpMethod.Get, RequestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject)), output: Output);
        me.Content.Should().NotBeNull();
        me.Content.DisplayName.Should().Be("Ann Smith");
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var person = await dbContext.People.SingleAsync(x => x.Id == response.Content.PersonId, TestContext.Current.CancellationToken);
        person.GivenName.Should().Be("Ann");
        person.GivenNameSource.Should().Be(ValueSource.IdentityProvider);
        person.FamilyName.Should().Be("Smith");
        person.FamilyNameSource.Should().Be(ValueSource.IdentityProvider);
        person.Locale.Should().Be("en-GB");
        person.LocaleSource.Should().Be(ValueSource.IdentityProvider);
        person.TimeZone.Should().Be("Europe/London");
        person.TimeZoneSource.Should().Be(ValueSource.IdentityProvider);
        var email = await dbContext.EmailAddresses.SingleAsync(x => x.PersonId == person.Id, TestContext.Current.CancellationToken);
        email.Address.Should().Be("ann@example.com");
        email.IsVerified.Should().BeTrue();
        email.IsPrimary.Should().BeTrue();
        email.Source.Should().Be(ValueSource.IdentityProvider);
        var phone = await dbContext.PhoneNumbers.SingleAsync(x => x.PersonId == person.Id, TestContext.Current.CancellationToken);
        phone.Number.Should().Be("+15550100100");
        phone.IsVerified.Should().BeTrue();
        phone.IsPrimary.Should().BeTrue();
    }

    [Theory]
    [InlineData(null, false)] // no claim
    [InlineData("false", false)]
    [InlineData("yes", false)]
    [InlineData("True", true)]
    public async Task Register_EmailVerifiedClaimAsString_VerifiedOnlyWhenBoolean(string? claim, bool expected)
    {
        // arrange
        var subject = NewSubject();
        var claims = new Dictionary<string, object> { ["email"] = "ann@example.com" };
        if (claim != null) claims["email_verified"] = claim;

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: NewRequest(subject, $"register-{subject}", claims), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var email = await dbContext.EmailAddresses.SingleAsync(x => x.PersonId == response.Content!.PersonId, TestContext.Current.CancellationToken);
        email.IsVerified.Should().Be(expected);
        email.IsPrimary.Should().BeTrue();
    }

    [Fact]
    public async Task Register_InvalidProfileValues_DroppedAndStatus201()
    {
        // arrange
        var subject = NewSubject();
        var claims = new Dictionary<string, object> { ["locale"] = "not a locale!", ["name"] = "Ann Smith", ["email"] = "not an email", ["phone_number"] = "12345" };

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: NewRequest(subject, $"register-{subject}", claims), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Content.Should().NotBeNull();
        response.Content.DisplayName.Should().Be("Ann Smith");
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var person = await dbContext.People.SingleAsync(x => x.Id == response.Content.PersonId, TestContext.Current.CancellationToken);
        person.Locale.Should().BeNull();
        (await dbContext.EmailAddresses.AnyAsync(x => x.PersonId == person.Id, TestContext.Current.CancellationToken)).Should().BeFalse();
        (await dbContext.PhoneNumbers.AnyAsync(x => x.PersonId == person.Id, TestContext.Current.CancellationToken)).Should().BeFalse();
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

    // every test that sends profile claims registers its own subject: the seeded logins and the other tests' logins must not get profile values
    private static string NewSubject() => $"profile-{Guid.CreateVersion7()}";

    private static FluentHttpRequest NewRequest(string subject, string username, IReadOnlyDictionary<string, object>? claims = null)
        => new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new RegisterUser { Username = username }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject, claims: claims));
}
