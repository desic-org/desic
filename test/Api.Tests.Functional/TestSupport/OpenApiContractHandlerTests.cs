using AwesomeAssertions;
using Microsoft.OpenApi;
using System.Net;
using System.Text;

namespace Desic.Api.Tests.Functional.TestSupport;

// makes sure that differences are really found, since the other tests only show that there are none
public class OpenApiContractHandlerTests
{
    private const string Id = "00000000-0000-0000-0000-000000000001";
    private const string ValidBody = $$"""{ "id": "{{Id}}", "on": "2026-01-01T00:00:00Z", "counts": [1, 2] }""";
    private const string Document = """
        {
          "openapi": "3.1.1",
          "info": { "title": "test", "version": "1" },
          "paths": {
            "/items/{id}": {
              "get": {
                "responses": {
                  "200": {
                    "description": "OK",
                    "headers": { "Entity-Id": { "required": true, "schema": { "type": "string" } } },
                    "content": { "application/json": { "schema": { "$ref": "#/components/schemas/Item" } } }
                  },
                  "204": { "description": "No Content" }
                }
              }
            }
          },
          "components": {
            "schemas": {
              "Item": {
                "type": "object",
                "required": [ "id" ],
                "properties": {
                  "id": { "type": "string", "format": "uuid" },
                  "on": { "type": "string", "format": "date-time" },
                  "counts": { "type": "array", "items": { "type": "integer" } }
                }
              }
            }
          }
        }
        """;

    [Theory]
    [InlineData("/items/1", 200, ValidBody)]
    [InlineData("/ITEMS/1", 200, ValidBody)]
    [InlineData("/items/1", 204, "")]
    [InlineData("/other", 500, "not documented")]
    public async Task SendAsync_MatchesDocumentOrUnknownPath_ResponseReturned(string path, int statusCode, string body)
    {
        // act
        using var response = await Send(path, statusCode, body);

        // assert
        ((int)response.StatusCode).Should().Be(statusCode);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Be(body);
    }

    [Theory]
    [InlineData(404, "", "the status code is not documented")]
    [InlineData(200, "", "the documented body is missing")]
    [InlineData(204, "{}", "the body is not documented")]
    [InlineData(200, "{}", "$.id is required but missing")]
    [InlineData(200, $$"""{ "id": "{{Id}}", "other": 1 }""", "$.other is not documented")]
    [InlineData(200, """{ "id": "1" }""", "$.id is not a uuid")]
    [InlineData(200, """{ "id": null }""", "$.id is a Null instead of String")]
    [InlineData(200, $$"""{ "id": "{{Id}}", "on": "2026-01-01T00:00:00" }""", "$.on is not a date-time in UTC")]
    [InlineData(200, $$"""{ "id": "{{Id}}", "on": "2026-01-01T00:00:00+01:00" }""", "$.on is not a date-time in UTC")]
    [InlineData(200, $$"""{ "id": "{{Id}}", "counts": [1, "2"] }""", "$.counts[1] is a String instead of Integer")]
    [InlineData(200, ValidBody, "the content type 'text/plain' is not documented", "text/plain")]
    [InlineData(200, ValidBody, "the required header Entity-Id is missing", "application/json", false)]
    public async Task SendAsync_DiffersFromDocument_Fails(int statusCode, string body, string expectedError, string contentType = "application/json", bool includeHeader = true)
    {
        // act
        var act = () => Send("/items/1", statusCode, body, contentType, includeHeader);

        // assert
        (await act.Should().ThrowAsync<Xunit.Sdk.FailException>()).Which.Message.Should().Contain(expectedError);
    }

    private static async Task<HttpResponseMessage> Send(string path, int statusCode, string body, string contentType = "application/json", bool includeHeader = true)
    {
        var response = new HttpResponseMessage((HttpStatusCode)statusCode) { Content = new StringContent(body, Encoding.UTF8, contentType) };
        if (includeHeader) response.Headers.Add("Entity-Id", Id);
        var document = OpenApiDocument.Parse(Document, OpenApiConstants.Json).Document!;
        using var client = new HttpClient(new OpenApiContractHandler(() => Task.FromResult(document)) { InnerHandler = new StubHandler(response) });
        return await client.GetAsync($"https://localhost{path}", TestContext.Current.CancellationToken);
    }

    private sealed class StubHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        private readonly HttpResponseMessage _response = response;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(_response);
    }
}
