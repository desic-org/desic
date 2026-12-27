using AwesomeAssertions;
using Desic.Bff.Tests.Functional.TestSupport;
using System.IO.Compression;
using System.Net;

namespace Desic.Bff.Tests.Functional;

// the built frontend, as when deployed (the files are in TestSupport/wwwroot)
public class FrontendFilesTests() : BffTests(useFrontendFiles: true)
{
    private const string BrowserEncodings = "gzip, deflate, br, zstd";

    [Theory]
    [InlineData("/")]
    [InlineData("/?signin=failed")]
    [InlineData("/index.html")]
    [InlineData("/path/of/the/frontend")]
    public async Task Page_NotSignedIn_IndexHtmlThatIsCheckedForNewVersions(string path)
    {
        // act
        var response = await Send(HttpMethod.Get, path, site: "none");

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        response.Headers.CacheControl!.ToString().Should().Be("no-cache");
        (await response.Content.ReadAsStringAsync(CancellationToken)).Should().Contain("test frontend");
        Destination.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Asset_NotSignedIn_CachedPermanently()
    {
        // act
        var response = await Send(HttpMethod.Get, "/assets/index-hash.js");

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/javascript");
        response.Headers.CacheControl!.ToString().Should().Be("public, max-age=31536000, immutable");
    }

    [Fact]
    public async Task Asset_Missing_Status404InsteadOfIndexHtml()
    {
        // act
        var response = await Send(HttpMethod.Get, "/assets/index-old.js");

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Headers.CacheControl.Should().BeNull();
    }

    [Fact]
    public async Task Api_NotSignedIn_Status401InsteadOfIndexHtml()
    {
        // act
        var response = await Send(HttpMethod.Get, "/api/v1/me");

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Api_SignedIn_Forwarded()
    {
        // arrange
        await SignIn();

        // act
        var response = await Send(HttpMethod.Get, "/api/v1/me");

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        Destination.Requests.Should().ContainSingle().Which.RequestUri.Should().Be($"{ApiAddress}/v1/me");
    }

    [Theory]
    [InlineData(BrowserEncodings, "gzip")]
    [InlineData("br", "")]
    [InlineData("identity", "")]
    [InlineData(null, "")]
    public async Task Asset_CompressionAccepted_CompressedThatWay(string? acceptEncoding, string expectedEncoding)
    {
        // act
        var response = await SendAccepting(acceptEncoding, "/assets/index-hash.js");

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        string.Join(',', response.Content.Headers.ContentEncoding).Should().Be(expectedEncoding);
        response.Headers.Vary.Should().Equal("Accept-Encoding"); // also when not compressed, for caches between the browser and the bff
        await using var body = await response.Content.ReadAsStreamAsync(CancellationToken);
        await using var content = expectedEncoding == "gzip" ? new GZipStream(body, CompressionMode.Decompress) : body;
        using var reader = new StreamReader(content);
        (await reader.ReadToEndAsync(CancellationToken)).Should().Contain("test asset");
    }

    [Fact]
    public async Task Asset_SameETagAsTheCompressedOne_Status304()
    {
        // arrange
        var compressed = await SendAccepting(BrowserEncodings, "/assets/index-hash.js");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/assets/index-hash.js");
        request.Headers.Add("Accept-Encoding", BrowserEncodings);
        request.Headers.IfNoneMatch.Add(compressed.Headers.ETag!);

        // act
        var response = await Client.SendAsync(request, CancellationToken);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.NotModified);
        response.Headers.Vary.Should().Equal("Accept-Encoding");
    }

    // the size of a compressed answer can reveal secrets in it, so this must never happen to the answers of the api
    // http is what the bff sees when a proxy handles https without telling it, and then EnableForHttps doesn't stop anything
    [Theory]
    [InlineData("https://bff.test/api/v1/me")]
    [InlineData("http://bff.test/api/v1/me")]
    [InlineData("https://bff.test/api/assets/index-hash.js")]
    [InlineData("http://bff.test/api/assets/index-hash.js")]
    [InlineData("https://bff.test/")]
    [InlineData("http://bff.test/")]
    public async Task OutsideOfAssets_CompressionAccepted_NotCompressed(string address)
    {
        // arrange
        var cookies = SetCookies(await SignIn()).Select(cookie => cookie.Split(';')[0]).Where(cookie => cookie.StartsWith(SessionCookieName, StringComparison.Ordinal));
        var sessionCookie = address.StartsWith("http:", StringComparison.Ordinal) ? string.Join("; ", cookies) : null; // the client adds it itself, but only with https

        // act
        var response = await SendAccepting(BrowserEncodings, address, sessionCookie);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentEncoding.Should().BeEmpty();
    }

    private Task<HttpResponseMessage> SendAccepting(string? acceptEncoding, string address, string? cookie = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        if (acceptEncoding != null) request.Headers.Add("Accept-Encoding", acceptEncoding);
        if (cookie != null) request.Headers.Add("Cookie", cookie);
        return Client.SendAsync(request, CancellationToken);
    }
}
