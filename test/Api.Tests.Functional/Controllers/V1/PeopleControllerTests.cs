using AwesomeAssertions;
using Desic.Application.People;
using Desic.Application.People.List;
using Desic.Application.Users;
using Desic.Application.Users.Register;
using Desic.Domain.Authorization;
using Desic.Domain.People;
using Desic.Domain.UserPermissions;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.TestData.People;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace Desic.Api.Tests.Functional.Controllers.V1;

public class PeopleControllerTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    private const string RequestUri = "/v1/people";

    [Fact]
    public async Task List_FilteredAndOrderedByTwoProperties_Status200WithExpectedPage()
    {
        // arrange
        var request = new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?nameContains=Predefined&orderBy=FamilyName&asc=false&startIndex=1&count=2&includeTotalCount=true");

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ListPeopleResult>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().NotBeNull();
        response.Content.TotalCount.Should().Be(4); // without the soft deleted person
        response.Content.Items.Select(x => x.FamilyName).Should().Equal("User 4", "User 2"); // "User 5" is on the previous page
        response.Content.Items.First().Should().BeEquivalentTo(new PersonView { Id = TestUsers.User04Active.PersonId, CreatedOn = TestUsers.User04Active.CreatedOn, DisplayName = "Predefined User 4", GivenName = "Predefined", FamilyName = "User 4", UserId = TestUsers.User04Active.Id });
    }

    [Fact]
    public async Task List_PersonWithoutUser_JsonHasNoUserId()
    {
        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?hasUser=false&nameContains=Contact&count=1"), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().Contain("\"displayName\":\"Contact Person 1001\"").And.NotContainAny("userId", "emailAddresses", "phoneNumbers");
    }

    [Fact]
    public async Task List_NameContainsOf200Characters_Status200()
        => (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?nameContains={new string('a', 200)}"), output: Output)).StatusCode.Should().Be(HttpStatusCode.OK);

    [Theory]
    [InlineData("orderBy=DisplayName&asc=true&asc=false")] // more directions than properties
    [InlineData("orderBy=FamilyName&orderBy=FamilyName")]
    [InlineData("orderBy=Version")] // not supported
    [InlineData("hasUser=maybe")]
    public async Task List_InvalidRequest_Status400(string query)
        => (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?{query}"), output: Output)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task List_NameContainsOf201Characters_Status400()
        => (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?nameContains={new string('a', 201)}"), output: Output)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Get_PersonExists_Status200WithPersonContactDetailsAndETag()
    {
        // arrange
        var user = TestUsers.User01Active;
        var request = new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{user.PersonId}");

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<PersonModel>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Message.Headers.ETag.Should().NotBeNull();
        response.Content.Should().NotBeNull();
        response.Content.Id.Should().Be(user.PersonId);
        response.Content.UserId.Should().Be(user.Id);
        response.Content.DisplayName.Should().Be("Predefined User 1");
        response.Content.EmailAddresses.Should().ContainSingle().Which.Address.Should().Be("predefined-1@desic.test");
        response.Content.PhoneNumbers.Should().ContainSingle().Which.Number.Should().Be("+15550100001");
        response.Content.DisplayNameSource.Should().Be(ValueSource.User);
    }

    [Fact]
    public async Task Get_SourceOfValues_JsonHasTheNames()
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{TestUsers.User01Active.PersonId}"), output: Output);

        response.Content.Should().Contain("\"displayNameSource\":\"User\"").And.Contain("\"source\":\"User\"");
    }

    // the administrator has every permission, so a user with only the one permission is needed to see the difference
    [Fact]
    public async Task Get_CallerWithOnlyReadPermission_JsonWithoutContactDetails()
    {
        // arrange
        var subject = "people-read-only";
        await RegisterWithPermissions(subject, Permissions.People.Read);

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: AsSubject(new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{TestUsers.User01Active.PersonId}"), subject), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().Contain("\"displayName\":\"Predefined User 1\"").And.NotContainAny("emailAddresses", "phoneNumbers", "predefined-1@desic.test", "15550100001");
    }

    [Fact]
    public async Task Get_CallerWithContactDetailsPermission_JsonWithContactDetails()
    {
        // arrange
        var subject = "people-read-contact-details";
        await RegisterWithPermissions(subject, Permissions.People.Read, Permissions.People.ReadContactDetails);

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: AsSubject(new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{TestUsers.User01Active.PersonId}"), subject), output: Output);

        // assert
        response.Content.Should().Contain("\"emailAddresses\"").And.Contain("predefined-1@desic.test").And.Contain("\"phoneNumbers\"");
    }

    [Fact]
    public async Task Get_OwnPersonWithoutAnyPermission_Status403AtTheEndpoint()
    {
        // arrange
        var subject = "people-own-no-permissions";
        var user = await Register(subject);

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: AsSubject(new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{user.PersonId}"), subject), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Get_PersonDoesNotExist_Status404NotFound()
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/a0000000-0000-0000-0000-000000000001"), output: Output); // does not exist in seeded data

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Should().NotBeNull();
        response.Content.Status.Should().Be(404);
    }

    [Fact]
    public async Task Get_PersonSoftDeleted_Status404NotFound()
        => (await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{TestUsers.User03DeletedInactive.PersonId}"), output: Output)).StatusCode.Should().Be(HttpStatusCode.NotFound); // exists (soft deleted) in seeded data

    [Fact]
    public async Task Get_ContactWithoutUser_Status200WithoutUserId()
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{TestPeople.GetId(TestPeople.FirstContactSequentialId)}"), output: Output);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().NotContain("userId");
    }

    private static FluentHttpRequest AsSubject(FluentHttpRequest request, string subject) => request.SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));

    private async Task<UserModel> Register(string subject)
    {
        var request = new FluentHttpRequest(HttpMethod.Post, "/v1/me").SetJsonContent(new RegisterUser { Username = subject }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: request, output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return response.Content!;
    }

    private async Task RegisterWithPermissions(string subject, params string[] permissions)
    {
        var user = await Register(subject);
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        dbContext.UserPermissions.AddRange(permissions.Select(x => new UserPermission { Id = dbContext.CreateSequentialGuid(), UserId = user.Id, Permission = x }));
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
