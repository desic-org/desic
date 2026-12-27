using AwesomeAssertions;
using Desic.Bff.Tests.Functional.TestSupport;
using System.Net;

namespace Desic.Bff.Tests.Functional;

public class ForwardingTests : BffTests
{
    [Fact]
    public async Task Api_NotSignedIn_Status401AndNotForwarded()
    {
        // act
        var response = await Send(HttpMethod.Get, "/api/v1/me");

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        Destination.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Api_SignedIn_ForwardedWithAccessTokenInsteadOfCookie()
    {
        // arrange
        await SignIn();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/users/1?x=1");
        request.Headers.Add("Authorization", "Bearer from-the-browser");
        request.Headers.Add("If-Match", "\"version\"");
        request.Headers.Add("Accept-Encoding", "br");

        // act
        var response = await Client.SendAsync(request, CancellationToken);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var forwarded = Destination.Requests.Should().ContainSingle().Subject;
        forwarded.RequestUri.Should().Be($"{ApiAddress}/v1/users/1?x=1");
        forwarded.Headers.GetValues("Authorization").Should().Equal("Bearer access-1");
        forwarded.Headers.GetValues("If-Match").Should().Equal("\"version\"");
        forwarded.Headers.Contains("Cookie").Should().BeFalse();
        forwarded.Headers.Contains("Accept-Encoding").Should().BeFalse(); // the api must not compress its answers
    }

    [Theory]
    [InlineData("/v1/users/1", "/api/v1/users/1")]
    [InlineData("https://other.test/1", "https://other.test/1")]
    public async Task Api_LocationInResponse_PathIsValidForTheBrowser(string location, string expectedLocation)
    {
        // arrange
        await SignIn();
        Destination.ResponseHeaders["Location"] = location;

        // act
        var response = await Send(HttpMethod.Post, "/api/v1/users");

        // assert
        response.Headers.Location!.OriginalString.Should().Be(expectedLocation);
    }

    [Theory]
    [InlineData("POST", "/api/v1/users", null)]
    [InlineData("POST", "/api/v1/users", "none")]
    [InlineData("PUT", "/api/v1/users/1", "same-site")]
    [InlineData("DELETE", "/api/v1/users/1", "cross-site")]
    [InlineData("DELETE", "/API/v1/users/1", "cross-site")]
    [InlineData("POST", "/bff/logout", "cross-site")]
    public async Task ChangingRequest_NotFromTheFrontend_Status403AndNothingHappens(string method, string path, string? site)
    {
        // arrange
        await SignIn();

        // act
        var response = await Send(new HttpMethod(method), path, site: site);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        Destination.Requests.Should().BeEmpty();
        (await Send(HttpMethod.Get, "/api/v1/me")).StatusCode.Should().Be(HttpStatusCode.OK); // still signed in
    }

    [Fact]
    public async Task Frontend_SignedIn_ForwardedWithoutCookieAndAccessToken()
    {
        // arrange
        await SignIn();

        // act
        var response = await Send(HttpMethod.Get, "/src/main.tsx");

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var forwarded = Destination.Requests.Should().ContainSingle().Subject;
        forwarded.RequestUri.Should().Be($"{FrontendAddress}/src/main.tsx");
        forwarded.Headers.Contains("Authorization").Should().BeFalse();
        forwarded.Headers.Contains("Cookie").Should().BeFalse();
    }

    [Fact]
    public async Task Frontend_FromDevServer_ItsInlineScriptsAreAllowed()
    {
        // act
        var response = await Send(HttpMethod.Get, "/");

        // assert
        response.Headers.GetValues("Content-Security-Policy").Should().Equal(SecurityHeaders.ContentSecurityPolicyDevServer);
    }
}
