using AwesomeAssertions;
using Desic.Application.IanaTimeZones;
using Desic.Application.IanaTimeZones.List;
using Desic.Application.Users.Register;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using System.Net;

namespace Desic.Api.Tests.Functional.Controllers.V1;

public class IanaTimeZonesControllerTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    private const string RequestUri = "/v1/iana-time-zones";

    // the form for a person asks for 1000 and shows no pages, so it misses time zones when that isn't all of them
    [Fact]
    public async Task List_NewUserWithoutPermissionsAsksFor1000_Status200WithEveryTimeZone()
    {
        // arrange
        var token = TestTokens.Create(subject: "iana-time-zones");
        var register = new FluentHttpRequest(HttpMethod.Post, "/v1/me").SetAuthorizationHeader("Bearer", token).SetJsonContent(new RegisterUser { Username = "iana-time-zones" });
        (await HttpClient.SendAsyncAndReadResponseAsString(request: register, output: Output)).StatusCode.Should().Be(HttpStatusCode.Created);
        var request = new FluentHttpRequest(HttpMethod.Get, RequestUri).SetAuthorizationHeader("Bearer", token).AddQueryStringParameter("Count", "1000").AddQueryStringParameter("IncludeTotalCount", "true");

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ListIanaTimeZonesResult>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().NotBeNull();
        response.Content.TotalCount.Should().BeGreaterThan(400);
        response.Content.Items.Should().HaveCount(response.Content.TotalCount.Value);
        response.Content.Items.Should().ContainSingle(x => x.Name == "Europe/Amsterdam").Which.Should().BeEquivalentTo(new IanaTimeZoneView { Name = "Europe/Amsterdam", CountryAlpha2 = "nl", CountryName = "Netherlands" });
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("many")]
    public async Task List_InvalidCount_Status400(string count)
    {
        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ValidationProblemDetails>(request: new FluentHttpRequest(HttpMethod.Get, RequestUri).AddQueryStringParameter("Count", count), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Should().NotBeNull();
        response.Content.Errors.Should().ContainKey("Count");
    }
}
