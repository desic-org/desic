using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Binders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using System.Net;
using System.Text.Json.Nodes;

namespace Desic.Api.Tests.Functional;

public class CommonFiltersTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    private const string AnyId = "a0000000-0000-0000-0000-000000000001"; // doesn't exist
    private static readonly string[] _filters = ["Id", "CreatedById", "CreatedByTypeKey", "CreatedOnMax", "CreatedOnMin", "ModifiedById", "ModifiedByTypeKey", "ModifiedOnMax", "ModifiedOnMin"];
    private static readonly string[] _deletedFilters = ["Deleted", "DeletedById", "DeletedByTypeKey", "DeletedOnMax", "DeletedOnMin"];
    private static readonly string[] _uris = ["/v1/iso3166-countries", "/v1/labels", "/v1/people", "/v1/processes", "/v1/roles", "/v1/users"];
    private static readonly string[] _urisWithDeleted = ["/v1/people", "/v1/roles", "/v1/users"];
    private static readonly string[] _urisWithoutId = ["/v1/cldr-locales", "/v1/iana-time-zones"]; // their items don't have an id

    // every list in the OpenAPI document has common filters, unless its items don't have an id, and each of them is really applied and validated, so a new list is checked without changing this test (it needs at least one item in the seeded data, and all of them created and modified by a label, process or user; one with deleted items also needs one of those, which this test can add itself)
    [Fact]
    public async Task List_EveryList_CommonFiltersAppliedAndValidated()
    {
        var paths = (await GetOpenApiDocument()).Paths;
        var allLists = paths
            .Where(x => !x.Key.Contains('{')) // not the lists below an item
            .Select(x => (Uri: x.Key, Get: x.Value.Operations!.GetValueOrDefault(HttpMethod.Get)))
            .Where(x => x.Get is not null && Has(x.Get, "Count"))
            .ToDictionary(x => x.Uri, x => x.Get!);
        allLists.Where(x => !Has(x.Value, "Id")).Select(x => x.Key).Should().BeEquivalentTo(_urisWithoutId, because: "every other list needs the common filters (see Entity Use Cases in new-entity.md)");

        var lists = allLists.Where(x => Has(x.Value, "Id")).ToDictionary();
        foreach (var uri in _uris) // so that a filter that disappears is noticed
            lists.Should().ContainKey(uri).WhoseValue.Parameters!.Select(x => x.Name).Should().Contain(_filters, because: uri);
        lists.Should().ContainKey("/v1/entity-types").WhoseValue.Parameters!.Select(x => x.Name).Should().Contain("Id").And.NotContain(_filters.Except(["Id"]), because: "nothing records when and by whom an entity type was created or modified");
        foreach (var uri in _urisWithDeleted)
            lists[uri].Parameters!.Select(x => x.Name).Should().Contain(_deletedFilters, because: uri);
        await AddItems();

        foreach (var (uri, operation) in lists)
        {
            var (total, id) = await Count(uri);
            total.Should().BePositive(because: $"{uri} needs an item in the seeded data to check its filters");

            await Check("Id", matches: $"Id={id}", expected: 1, matchesNothing: $"Id={AnyId}", invalid: $"Id[]={AnyId}");
            foreach (var name in new[] { "Created", "Modified" })
            {
                await Check($"{name}ById", matches: null, expected: 0, matchesNothing: $"{name}ById={AnyId}", invalid: $"{name}ById[]={AnyId}"); // who created the items differs per list, CommonFiltersTests of the integration tests checks what is found
                await Check($"{name}ByTypeKey", matches: $"{name}ByTypeKey=labl&{name}ByTypeKey=proc&{name}ByTypeKey=user", expected: total, matchesNothing: $"{name}ByTypeKey=ctry", invalid: $"{name}ByTypeKey=usr"); // nothing is created by a country
                await Check($"{name}OnMax", matches: $"{name}OnMax=2999-01-01T00:00:00Z", expected: total, matchesNothing: $"{name}OnMax=1900-01-01T00:00:00Z", invalid: $"{name}OnMax=2026-12-09");
                await Check($"{name}OnMin", matches: $"{name}OnMin=1900-01-01T00:00:00Z", expected: total, matchesNothing: $"{name}OnMin=2999-01-01T00:00:00Z", invalid: $"{name}OnMin=2026-12-09");
            }

            if (Has(operation, "Deleted"))
            {
                var (totalDeleted, deletedId) = await Count(uri, "Deleted=Only");
                totalDeleted.Should().BePositive(because: $"{uri} needs a deleted item, in the seeded data or added by this test, to check its filters");
                (await Count(uri, "Deleted=Exclude")).Total.Should().Be(total, because: $"{uri}: deleted items are only returned when they are requested");
                (await Count(uri, "Deleted=Include")).Total.Should().Be(total + totalDeleted, because: $"{uri}?Deleted=Include");
                var (deletedUri, newestUri) = ($"{uri}/{deletedId}", $"{uri}/{(await Items("OrderBy=CreatedOn&Asc=false"))[0]["id"]}");
                (await Count(uri, $"Id={deletedId}")).Total.Should().Be(0, because: $"{uri}: {deletedId} is deleted");
                (await AreDeleted("Deleted=Only")).Should().OnlyContain(x => x, because: $"{uri}: deleted items need a deleted object to recognize them (does its view derive from SoftDeletableModel?)");
                (await AreDeleted("Deleted=Exclude")).Should().OnlyContain(x => !x, because: uri);
                (await Items("Deleted=Include&Count=100")).Where(x => x["deleted"] == null).Select(x => x.ToJsonString()).Should().Equal((await Items("Deleted=Exclude&Count=100")).Select(x => x.ToJsonString()), because: $"{uri}: an item that isn't deleted never shows anything that was removed from it (see WithDeleted)");
                if (paths.Any(x => x.Key.EndsWith('}') && x.Key[..x.Key.LastIndexOf('/')] == uri && x.Value.Operations!.ContainsKey(HttpMethod.Get)))
                {
                    (await Send(deletedUri)).StatusCode.Should().Be(HttpStatusCode.NotFound, because: deletedUri);
                    (await Get($"{deletedUri}?Deleted=Include"))["deleted"].Should().NotBeNull(because: deletedUri);
                    (await Get($"{deletedUri}?Deleted=Only"))["deleted"].Should().NotBeNull(because: deletedUri);
                    (await Send($"{newestUri}?Deleted=Only")).StatusCode.Should().Be(HttpStatusCode.NotFound, because: newestUri);
                    (await Get($"{newestUri}?Deleted=Include")).ToJsonString().Should().Be((await Get(newestUri)).ToJsonString(), because: $"{newestUri} isn't deleted, so it never shows anything that was removed from it (see WithDeleted)");
                }
                await Check("DeletedById", matches: null, expected: 0, matchesNothing: $"Deleted=Include&DeletedById={AnyId}", invalid: $"Deleted=Include&DeletedById[]={AnyId}");
                await Check("DeletedByTypeKey", matches: "Deleted=Include&DeletedByTypeKey=labl&DeletedByTypeKey=proc&DeletedByTypeKey=user", expected: totalDeleted, matchesNothing: "Deleted=Include&DeletedByTypeKey=ctry", invalid: "DeletedByTypeKey=user");
                await Check("DeletedOnMax", matches: "Deleted=Include&DeletedOnMax=2999-01-01T00:00:00Z", expected: totalDeleted, matchesNothing: "Deleted=Include&DeletedOnMax=1900-01-01T00:00:00Z", invalid: "DeletedOnMax=2999-01-01T00:00:00Z");
                await Check("DeletedOnMin", matches: "Deleted=Include&DeletedOnMin=1900-01-01T00:00:00Z", expected: totalDeleted, matchesNothing: "Deleted=Include&DeletedOnMin=2999-01-01T00:00:00Z", invalid: "DeletedOnMin=1900-01-01T00:00:00Z");
            }

            async Task<List<bool>> AreDeleted(string query) => [.. (await Items(query)).Select(x => x["deleted"] != null)];

            async Task<List<JsonNode>> Items(string query) => [.. (await Get($"{uri}?{query}"))["items"]!.AsArray().Select(x => x!)];

            async Task Check(string filter, string? matches, int expected, string matchesNothing, string invalid)
            {
                if (!Has(operation, filter)) return;
                if (matches != null) (await Count(uri, matches)).Total.Should().Be(expected, because: $"{uri}?{matches}");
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
    [InlineData("CreatedById=")]
    [InlineData("CreatedByTypeKey=")]
    [InlineData("CreatedByTypeKey=user&CreatedByTypeKey=usr")]
    [InlineData("CreatedByTypeKey=%20user")]
    [InlineData("ModifiedById=nonsense")]
    [InlineData("ModifiedByTypeKey=user&ModifiedByTypeKey=")]
    [InlineData("Deleted=")]
    [InlineData("Deleted=true")]
    [InlineData("Deleted=3")]
    [InlineData("Deleted=Include,Only")]
    [InlineData($"DeletedById={AnyId}")]
    [InlineData($"DeletedById={AnyId}&Deleted=exclude")]
    [InlineData("DeletedOnMin=2026-12-09&Deleted=only")]
    public async Task List_InvalidValues_Status400KeyedByFilter(string query)
        => AssertInvalid(await Send($"/v1/roles?{query}"), filter: query[..query.IndexOfAny(['=', '['])], because: query);

    // longer than any name; without a limit, SQL Server gives an error for a text of more than about 4,000 characters
    [Theory]
    [InlineData("/v1/entity-types", "NameContains", 50)]
    [InlineData("/v1/iso3166-countries", "NameContains", 100)]
    [InlineData("/v1/labels", "NameContains", 250)]
    [InlineData("/v1/people", "NameContains", 200)]
    [InlineData("/v1/processes", "NameContains", 250)]
    [InlineData("/v1/roles", "NameContains", 100)]
    [InlineData("/v1/users", "UsernameContains", 100)]
    public async Task List_TextToSearchTooLong_Status400KeyedByFilter(string uri, string filter, int maximumLength)
    {
        (await Send($"{uri}?{filter}={new string('a', maximumLength)}")).StatusCode.Should().Be(HttpStatusCode.OK);
        AssertInvalid(await Send($"{uri}?{filter}={new string('a', maximumLength + 1)}"), filter, because: uri);
        AssertInvalid(await Send($"{uri}?{filter}={new string('a', 5000)}"), filter, because: uri);
    }

    [Theory]
    [InlineData(50, HttpStatusCode.OK)]
    [InlineData(51, HttpStatusCode.BadRequest)]
    public async Task List_ManyIds_AtMost50(int count, HttpStatusCode expected)
        => (await Send($"/v1/roles?{string.Join('&', Enumerable.Repeat($"Id={AnyId}", count))}")).StatusCode.Should().Be(expected);

    // the filter by role of the users follows the same rules as the common ones by id
    [Theory]
    [InlineData("RoleId=")]
    [InlineData("RoleId=nonsense")]
    [InlineData($"RoleId={AnyId}&RoleId=")]
    [InlineData($"RoleId={AnyId}&RoleId=nonsense")]
    [InlineData($"RoleId={AnyId},{AnyId}")]
    [InlineData($"RoleId[]={AnyId}")]
    public async Task List_InvalidRoleIds_Status400KeyedByFilter(string query)
        => AssertInvalid(await Send($"/v1/users?{query}"), filter: "RoleId", because: query);

    [Theory]
    [InlineData(1, HttpStatusCode.OK)]
    [InlineData(50, HttpStatusCode.OK)]
    [InlineData(51, HttpStatusCode.BadRequest)]
    public async Task List_ManyRoleIds_AtMost50(int count, HttpStatusCode expected)
        => (await Send($"/v1/users?{string.Join('&', Enumerable.Repeat($"RoleId={AnyId}", count))}")).StatusCode.Should().Be(expected);

    [Theory]
    [InlineData("2026-12-09T15:05:00")] // no offset
    [InlineData("2026-12-09")]
    [InlineData("2026-12-09T15:05Z")] // no seconds
    [InlineData("2026-12-09t15:05:00z")]
    [InlineData("2026-12-09T15:05:00+01:00")] // a + in an address is a space
    [InlineData("09/12/2026 15:00Z")]
    [InlineData("15:05Z")]
    [InlineData("2026-02-30T00:00:00Z")]
    [InlineData("9999-12-31T23:59:59-01:00")] // doesn't exist in UTC
    [InlineData("nonsense")]
    [InlineData("")]
    [InlineData("%20")]
    [InlineData("2026-12-09T15:05:00Z&CreatedOnMin=2026-12-10T15:05:00Z")]
    public async Task List_InvalidDate_Status400KeyedByFilterWithExample(string value)
    {
        var response = await Send($"/v1/roles?CreatedOnMin={value}");
        AssertInvalid(response, filter: "CreatedOnMin", because: value);
        JsonNode.Parse(response.Content!)!["errors"]!["CreatedOnMin"]![0]!.GetValue<string>().Should().Contain("2026-12-09T15:05:00Z").And.Contain("%2B");
    }

    [Theory]
    [InlineData("2999-12-09T15:05:00.0000000Z", 0)]
    [InlineData("1999-12-31T23:59:59.9999999Z", 1)]
    [InlineData("2000-01-01T01:00:00%2B01:00", 1)] // exactly the moment at which the user was created
    [InlineData("1999-12-31T19:00:00-05:00", 1)]
    [InlineData("2000-01-01T00:00:00.000000001Z", 1)] // more decimals than are stored
    [InlineData("2000-01-01T00:00:00.0000001Z", 0)]
    [InlineData("2000-01-01T00:00:00-00:01", 0)] // a minute later
    public async Task List_DateWithOffset_ComparedInUtc(string createdOnMin, int expected)
        => (await Count("/v1/users", $"username=predefined-1&createdOnMin={createdOnMin}")).Total.Should().Be(expected);

    // no endpoint has a date in a header yet, so nothing else would notice that it is missing when the binder for dates goes before the one for headers
    [Fact]
    public void ModelBinderProviders_BinderForDates_AfterTheOneForHeadersAndBeforeTheOneOfTheFramework()
    {
        var providers = Services.GetRequiredService<IOptions<MvcOptions>>().Value.ModelBinderProviders.Select(x => x.GetType()).ToList();

        providers.IndexOf(typeof(UtcDateTimeModelBinderProvider)).Should().BeGreaterThan(providers.IndexOf(typeof(HeaderModelBinderProvider)))
            .And.Be(providers.IndexOf(typeof(DateTimeModelBinderProvider)) - 1);
    }

    // the dates of an answer can be used as a filter, with all their decimals
    [Fact]
    public async Task List_DatesOfAnAnswerAsFilter_SameItemFound()
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Post, "/v1/roles").SetJsonContent(new { name = "dates-of-an-answer" }).AddHeader("Prefer", "return=representation"), output: Output);
        var role = JsonNode.Parse(response.Content!)!;
        var (createdOn, modifiedOn) = (role["created"]!["on"]!.GetValue<string>(), role["modified"]!["on"]!.GetValue<string>());

        var (total, id) = await Count("/v1/roles", $"CreatedOnMin={createdOn}&CreatedOnMax={createdOn}&ModifiedOnMin={modifiedOn}&ModifiedOnMax={modifiedOn}");

        total.Should().Be(1);
        id.Should().Be(role["id"]!.GetValue<string>());
    }

    // capitals don't count
    [Theory]
    [InlineData("deleted=only", 1)]
    [InlineData("DELETED=INCLUDE", 1)]
    [InlineData("Deleted=exclude", 0)]
    public async Task List_DeletedWithOtherCapitals_Works(string query, int expected)
        => (await Count("/v1/users", $"Username=predefined-3&{query}")).Total.Should().Be(expected);

    // a deleted role (the seeded data has none), and a role and user (with a person) that had a permission, a role and contact details that were removed, which must never show up again;
    // these are the newest of their lists, because that is the item that the test also gets by its id
    private async Task AddItems()
    {
        await Change(HttpMethod.Delete, await Add("/v1/roles", new { name = "deleted-role" }));

        var role = await Add("/v1/roles", new { name = "after-the-deleted-role" });
        var user = await Add("/v1/users", new { username = "after-the-deleted-user" });
        foreach (var removed in new[] { $"{role}/permissions/users.read", $"{user}/permissions/users.read", $"{user}/roles/{role[(role.LastIndexOf('/') + 1)..]}" })
        {
            await Change(HttpMethod.Put, removed);
            await Change(HttpMethod.Delete, removed);
        }

        var person = $"/v1/people/{(await Get(user))["personId"]}";
        await Change(HttpMethod.Put, $"{person}/contact-details", new { emailAddresses = new[] { new { address = "removed@example.com", isPrimary = true } }, phoneNumbers = new[] { new { number = "+31612345678", isPrimary = true } } }, versionOf: person);
        (await Get(person))["emailAddresses"]!.AsArray().Should().ContainSingle();
        await Change(HttpMethod.Put, $"{person}/contact-details", new { emailAddresses = Array.Empty<object>(), phoneNumbers = Array.Empty<object>() }, versionOf: person);
        (await Get(person))["emailAddresses"]!.AsArray().Should().BeEmpty();
        (await Get(person))["phoneNumbers"]!.AsArray().Should().BeEmpty();
    }

    // returns the address of the new item
    private async Task<string> Add(string uri, object content)
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Post, uri).SetJsonContent(content), output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.Created, because: uri);
        return $"{uri}/{response.Message.Headers.GetValues("Entity-Id").Single()}";
    }

    private async Task Change(HttpMethod method, string uri, object? content = null, string? versionOf = null)
    {
        var request = new FluentHttpRequest(method, uri);
        if (content != null) request.SetJsonContent(content);
        if (versionOf != null) request.AddHeader(Headers.Keys.IfMatch, (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, versionOf), output: Output)).Message.Headers.ETag!.ToString());
        (await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output)).Message.IsSuccessStatusCode.Should().BeTrue(because: $"{method} {uri}");
    }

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

    private async Task<JsonNode> Get(string requestUri)
    {
        var response = await Send(requestUri);
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: requestUri);
        return JsonNode.Parse(response.Content!)!;
    }

    private async Task<(HttpStatusCode StatusCode, string? Content)> Send(string requestUri)
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, requestUri), output: Output);
        return (response.StatusCode, response.Content);
    }
}
