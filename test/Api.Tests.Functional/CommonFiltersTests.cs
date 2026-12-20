using AwesomeAssertions;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.OpenApi;
using System.Net;
using System.Text.Json.Nodes;

namespace Desic.Api.Tests.Functional;

public class CommonFiltersTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    private const string AnyId = "a0000000-0000-0000-0000-000000000001"; // doesn't exist
    private static readonly string[] _filters = ["Id"];
    private static readonly string[] _uris = ["/v1/iso3166-countries", "/v1/people", "/v1/roles", "/v1/users"];

    // each common filter of every list in the OpenAPI document is really applied and validated, so a new list is checked without changing this test (it needs at least one item in the seeded data)
    [Fact]
    public async Task List_EveryListWithCommonFilters_AppliedAndValidated()
    {
        var lists = (await GetOpenApiDocument()).Paths
            .Where(x => !x.Key.Contains('{')) // not the lists below an item
            .Select(x => (Uri: x.Key, Get: x.Value.Operations!.GetValueOrDefault(HttpMethod.Get)))
            .Where(x => x.Get is not null && Has(x.Get, "Count") && Has(x.Get, "Id"))
            .ToDictionary(x => x.Uri, x => x.Get!);
        foreach (var uri in _uris) // so that a filter that disappears is noticed
            lists.Should().ContainKey(uri).WhoseValue.Parameters!.Select(x => x.Name).Should().Contain(_filters, because: uri);

        foreach (var (uri, operation) in lists)
        {
            var (total, id) = await Count(uri);
            total.Should().BePositive(because: $"{uri} needs an item in the seeded data to check its filters");

            await Check("Id", matches: $"Id={id}", expected: 1, matchesNothing: $"Id={AnyId}", invalid: $"Id[]={AnyId}");

            async Task Check(string filter, string matches, int expected, string matchesNothing, string invalid)
            {
                if (!Has(operation, filter)) return;
                (await Count(uri, matches)).Total.Should().Be(expected, because: $"{uri}?{matches}");
                (await Count(uri, matchesNothing)).Total.Should().Be(0, because: $"{uri}?{matchesNothing}");
                AssertInvalid(await Send($"{uri}?{invalid}"), filter, because: $"{uri}: {filter} has to be validated");
            }
        }

        static bool Has(OpenApiOperation operation, string parameter) => operation.Parameters?.Any(x => x.Name == parameter) == true;
    }

    [Theory]
    [InlineData("Id=")]
    [InlineData($"Id={AnyId}&Id=")]
    [InlineData($"Id={AnyId}&Id=nonsense")]
    [InlineData($"Id={AnyId},{AnyId}")]
    [InlineData($"Id[]={AnyId}")]
    [InlineData("Id=nonsense")]
    public async Task List_InvalidValues_Status400KeyedByFilter(string query)
        => AssertInvalid(await Send($"/v1/roles?{query}"), filter: query[..query.IndexOfAny(['=', '['])], because: query);

    [Theory]
    [InlineData(50, HttpStatusCode.OK)]
    [InlineData(51, HttpStatusCode.BadRequest)]
    public async Task List_ManyIds_AtMost50(int count, HttpStatusCode expected)
        => (await Send($"/v1/roles?{string.Join('&', Enumerable.Repeat($"Id={AnyId}", count))}")).StatusCode.Should().Be(expected);

    private static void AssertInvalid((HttpStatusCode StatusCode, string? Content) response, string filter, string because)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, because: because);
        JsonNode.Parse(response.Content!)!["errors"]!.AsObject().Should().ContainSingle(because: because).Which.Key.Should().Be(filter, because: because);
    }

    // how many items match, and the id of the first one
    private async Task<(int Total, string? Id)> Count(string uri, string query = "")
    {
        var response = await Send($"{uri}?IncludeTotalCount=true&{query}");
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: $"{uri}?{query}");
        var list = JsonNode.Parse(response.Content!)!;
        list["totalCount"].Should().NotBeNull(because: $"{uri} has to support IncludeTotalCount to check its filters");
        return (list["totalCount"]!.GetValue<int>(), list["items"]!.AsArray().FirstOrDefault()?["id"]?.GetValue<string>());
    }

    private async Task<(HttpStatusCode StatusCode, string? Content)> Send(string requestUri)
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, requestUri), output: Output);
        return (response.StatusCode, response.Content);
    }
}
