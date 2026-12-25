using AwesomeAssertions;
using Desic.Application.Users;
using Desic.Application.Users.Register;
using Desic.Domain.UserListPreferences;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;

namespace Desic.Api.Tests.Functional.Controllers.V1;

public class MyPreferencesControllerTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output, authenticated: false), IClassFixture<SeededAppDatabase>
{
    private const string AppearanceUri = "/v1/me/preferences/appearance";
    private const string PeopleUri = "/v1/me/preferences/lists/people";
    private const string RequestUri = "/v1/me/preferences";

    [Fact]
    public async Task Update_ChoicesOfTwoUsers_InMeOfTheCallerOnlyUntilReset()
    {
        // arrange
        var (first, second) = ((await Register()).Subject, (await Register()).Subject);
        await VerifyPreferences(first, """{"lists":[]}"""); // nothing chosen yet

        // act and assert
        await Update(first, AppearanceUri, """{"theme":"Dark","mainColor":"Teal"}""");
        await Update(first, "/v1/me/preferences/lists/users", """{"addedColumns":["Id"],"hiddenColumns":[]}""");
        await Update(first, PeopleUri, """{"pageSize":100,"addedColumns":[],"hiddenColumns":["User"]}""");
        await Update(first, PeopleUri, """{"pageSize":25,"addedColumns":["Id","é\"<"],"hiddenColumns":["Created","Family name"]}""");
        await Update(second, PeopleUri, """{"addedColumns":[],"hiddenColumns":["Created"]}""");
        await VerifyPreferences(first, """
            {
              "appearance": { "theme": "Dark", "mainColor": "Teal" },
              "lists": [
                { "list": "people", "pageSize": 25, "addedColumns": ["Id", "é\"<"], "hiddenColumns": ["Created", "Family name"] },
                { "list": "users", "addedColumns": ["Id"], "hiddenColumns": [] }
              ]
            }
            """);

        (await Send(first, HttpMethod.Delete, RequestUri)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Send(first, HttpMethod.Delete, RequestUri)).StatusCode.Should().Be(HttpStatusCode.NoContent); // nothing left

        await VerifyPreferences(first, """{"lists":[]}""");
        await VerifyPreferences(second, """{"lists":[{"list":"people","addedColumns":[],"hiddenColumns":["Created"]}]}""");
    }

    // a caller only has their own choices, whatever id they send
    [Fact]
    public async Task UpdateAndReset_IdOfAnotherUserInAddressAndBody_OnlyThoseOfTheCallerChanged()
    {
        // arrange
        var ((caller, _), (other, otherUser)) = (await Register(), await Register());
        const string otherPreferences = """{"appearance":{"theme":"Light","mainColor":"Green"},"lists":[{"list":"people","pageSize":50,"addedColumns":[],"hiddenColumns":[]}]}""";
        await Update(other, AppearanceUri, """{"theme":"Light","mainColor":"Green"}""");
        await Update(other, PeopleUri, """{"pageSize":50,"addedColumns":[],"hiddenColumns":[]}""");
        var query = $"?id={otherUser.Id}&userId={otherUser.Id}&currentUser.id={otherUser.Id}&currentUser={otherUser.Id}";
        var ids = $"\"id\":\"{otherUser.Id}\",\"userId\":\"{otherUser.Id}\",\"currentUser\":{{\"id\":\"{otherUser.Id}\"}}";

        // act and assert
        await Update(caller, AppearanceUri + query, $$"""{{{ids}},"theme":"Dark","mainColor":"Teal"}""");
        await Update(caller, PeopleUri + query, $$"""{{{ids}},"pageSize":25,"addedColumns":[],"hiddenColumns":[]}""");
        await VerifyPreferences(caller, """{"appearance":{"theme":"Dark","mainColor":"Teal"},"lists":[{"list":"people","pageSize":25,"addedColumns":[],"hiddenColumns":[]}]}""");
        await VerifyPreferences(other, otherPreferences);

        (await Send(caller, HttpMethod.Delete, RequestUri + query)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await VerifyPreferences(caller, """{"lists":[]}""");
        await VerifyPreferences(other, otherPreferences);

        foreach (var uri in new[] { $"/v1/users/{otherUser.Id}/preferences", $"{RequestUri}/{otherUser.Id}" })
            (await Send(caller, HttpMethod.Delete, uri)).StatusCode.Should().Be(HttpStatusCode.NotFound, because: uri);
    }

    [Theory]
    [InlineData(AppearanceUri, """{"theme":"Pink","mainColor":"Teal"}""", null)]
    [InlineData(AppearanceUri, """{"theme":7,"mainColor":"Teal"}""", "Theme")]
    [InlineData(AppearanceUri, """{"theme":"Dark","mainColor":"-1"}""", "MainColor")]
    [InlineData(AppearanceUri, """{"theme":"Dark"}""", null)]
    [InlineData(AppearanceUri, """{"theme":null,"mainColor":"Teal"}""", null)]
    [InlineData("/v1/me/preferences/lists/People", """{"addedColumns":[],"hiddenColumns":[]}""", "List")]
    [InlineData("/v1/me/preferences/lists/a%0A", """{"addedColumns":[],"hiddenColumns":[]}""", "List")]
    [InlineData("/v1/me/preferences/lists/a%2Fb", """{"addedColumns":[],"hiddenColumns":[]}""", "List")]
    [InlineData(PeopleUri, """{"addedColumns":[],"hiddenColumns":[],"pageSize":0}""", "PageSize")]
    [InlineData(PeopleUri, """{"addedColumns":[],"hiddenColumns":[],"pageSize":1001}""", "PageSize")]
    [InlineData(PeopleUri, """{"addedColumns":[null],"hiddenColumns":[]}""", "AddedColumns")]
    [InlineData(PeopleUri, """{"addedColumns":[],"hiddenColumns":["012345678901234567890123456789012345678901234567890"]}""", "HiddenColumns")] // 51
    [InlineData(PeopleUri, """{"addedColumns":null,"hiddenColumns":[]}""", null)]
    [InlineData(PeopleUri, """{"hiddenColumns":[]}""", null)]
    public async Task Update_Invalid_Status400AndNothingSaved(string requestUri, string body, string? errorKey) // without a key the body can't be read
    {
        // arrange
        var subject = (await Register()).Subject;

        // act
        var response = await Send(subject, HttpMethod.Put, requestUri, body);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        if (errorKey != null) (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestContext.Current.CancellationToken))!.Errors.Keys.Should().Equal(errorKey);
        await VerifyPreferences(subject, """{"lists":[]}""");
    }

    [Fact]
    public async Task UpdateList_MaximumReached_Status400OnlyForAnotherList()
    {
        // arrange
        var subject = (await Register()).Subject;
        for (var i = 0; i < UserListPreference.MaxPerUser; i++) await Update(subject, $"/v1/me/preferences/lists/list-{i}", """{"addedColumns":[],"hiddenColumns":[]}""");

        // act and assert
        (await Send(subject, HttpMethod.Put, PeopleUri, """{"addedColumns":[],"hiddenColumns":[]}""")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await Update(subject, "/v1/me/preferences/lists/list-0", """{"addedColumns":["Id"],"hiddenColumns":[]}""");
    }

    private async Task<(string Subject, UserModel User)> Register()
    {
        var subject = $"preferences-{Guid.CreateVersion7()}";
        var request = new FluentHttpRequest(HttpMethod.Post, "/v1/me").SetJsonContent(new RegisterUser { Username = subject }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: request, output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (subject, response.Content!);
    }

    private async Task<HttpResponseMessage> Send(string subject, HttpMethod method, string requestUri, string? body = null)
    {
        var request = new FluentHttpRequest(method, requestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject)).HttpRequestMessage;
        if (body != null) request.Content = new StringContent(body, Encoding.UTF8, "application/json"); // as text, to also send what the models can't contain
        return await HttpClient.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task Update(string subject, string requestUri, string body) => (await Send(subject, HttpMethod.Put, requestUri, body)).StatusCode.Should().Be(HttpStatusCode.NoContent);

    private async Task VerifyPreferences(string subject, string expected)
    {
        var response = await Send(subject, HttpMethod.Get, "/v1/me");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var preferences = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!["preferences"];
        JsonNode.DeepEquals(preferences, JsonNode.Parse(expected)).Should().BeTrue(because: $"{preferences?.ToJsonString()} should be {expected}");
    }
}
