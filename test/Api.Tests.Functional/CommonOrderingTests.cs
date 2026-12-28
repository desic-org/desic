using AwesomeAssertions;
using Desic.Domain.Labels;
using Desic.Domain.Processes;
using Desic.Infrastructure.Data;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.Extensions.DependencyInjection;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Desic.Api.Tests.Functional;

public class CommonOrderingTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    // every list in the OpenAPI document that can be ordered, by each of its values and in both directions, so a new list is checked without changing this test
    // it needs at least two items, and for a list with deleted items one of those and a newer one that isn't deleted (see AddItems); that items with the same value have a fixed order is only noticed when the database sorts them itself instead of following an index, so EnumQueryableOrdererTests verifies that
    [Fact]
    public async Task List_EveryListAndOrder_FixedOrderAndEveryItemOnOnePage()
    {
        var lists = (await GetOpenApiDocument()).Paths
            .Where(x => !x.Key.Contains('{')) // not the lists below an item
            .Select(x => (Uri: x.Key, Parameters: x.Value.Operations!.GetValueOrDefault(HttpMethod.Get)?.Parameters))
            .Where(x => x.Parameters?.Any(x => x.Name == "OrderBy") == true)
            .Select(x => (x.Uri, OrderBy: x.Parameters!.Single(x => x.Name == "OrderBy").Schema!.Items!.Enum!.Select(x => x.GetValue<string>()).ToList(), HasDeleted: x.Parameters!.Any(x => x.Name == "Deleted")))
            .ToList();
        lists.Select(x => x.Uri).Should().Contain(["/v1/entity-types", "/v1/iso3166-countries", "/v1/labels", "/v1/people", "/v1/processes", "/v1/roles", "/v1/users"]); // so that one that disappears is noticed
        await AddItems();

        foreach (var (uri, orderBy, hasDeleted) in lists)
        {
            var query = hasDeleted ? "Deleted=Include&" : "";
            var all = await GetAll($"{uri}?{query}", pageSize: 100);
            all.Should().HaveCountGreaterThan(1, because: $"{uri} needs items to check their order");
            var sameTwice = $"{uri}?OrderBy={orderBy[0]}&OrderBy={orderBy[0]}";
            (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, sameTwice), output: Output)).StatusCode.Should().Be(HttpStatusCode.BadRequest, because: $"{sameTwice}: the validator of the request needs OrderingMethodValidator, which also refuses too many orders");
            foreach (var property in orderBy)
            {
                var because = $"{uri} ordered by {property}";
                var ascending = await GetAll($"{uri}?{query}OrderBy={property}&Asc=true&", pageSize: (all.Count / 3) + 1);
                var descending = await GetAll($"{uri}?{query}OrderBy={property}&Asc=false&", pageSize: 100);

                ascending.Select(x => x.ToJsonString()).Should().BeEquivalentTo(all.Select(x => x.ToJsonString()), because: $"{because}: every item is on one page");
                descending.Select(x => x.ToJsonString()).Should().Equal(ascending.Select(x => x.ToJsonString()).Reverse(), because: $"{because}: the other direction is exactly the reverse, also for items with the same value (see EnumQueryableOrderer)");
                if (GetValue(property) is { } getValue) ascending.Select(getValue).Should().BeInAscendingOrder(because: because); // without a value comes first
                if (hasDeleted && property is "CreatedOn" or "ModifiedOn")
                    ascending.SkipWhile(x => x["deleted"] == null).Should().Contain(x => x["deleted"] == null, because: $"{uri} needs a deleted item and a newer one that isn't deleted, otherwise ordering by {property} instead of DeletedOn isn't noticed");
            }

            // how to compare the values of an order; null for text and ids, because each database has its own order for those
            Func<JsonNode, IComparable?>? GetValue(string property)
            {
                var name = JsonNamingPolicy.CamelCase.ConvertName(property);
                if (name is "createdOn" or "deletedOn" or "modifiedOn")
                {
                    var action = name[..^2]; // e.g. created, which has the date as created.on
                    if (action != "deleted") all.Should().OnlyContain(x => x[action] != null, because: $"{uri} can be ordered by {property}, so it has to return it");
                    return x => ToDate(x[action]?["on"]);
                }
                if (name.EndsWith("On", StringComparison.Ordinal)) return x => ToDate(x[name]); // the names of all other dates end with it too
                return all.Select(x => x[name]?.GetValueKind()).FirstOrDefault(x => x != null) switch
                {
                    JsonValueKind.Number => x => x[name]?.GetValue<decimal>(),
                    JsonValueKind.True or JsonValueKind.False => x => x[name]?.GetValue<bool>(),
                    _ => null,
                };
            }
        }
    }

    [Theory]
    [InlineData("OrderBy=Name&OrderBy=Id&OrderBy=CreatedOn&OrderBy=ModifiedOn", "OrderBy", "OrderBy can have at most 3 values")]
    [InlineData("OrderBy=Name&OrderBy=Name", "OrderBy", "Each OrderBy value can be used only once")]
    [InlineData("OrderBy=Name&Asc=true&Asc=false", null, "There are more Asc values than OrderBy values")] // not a rule of a validator, so there are no errors
    public async Task List_InvalidOrder_Status400WithReason(string query, string? key, string expected)
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"/v1/roles?{query}"), output: Output);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = JsonNode.Parse(response.Content!)!;
        if (key == null) problem["detail"]!.GetValue<string>().Should().Be(expected);
        else problem["errors"]![key]!.AsArray().Select(x => x!.GetValue<string>()).Should().Equal(expected);
    }

    private static DateTime? ToDate(JsonNode? value) => value == null ? null : DateTime.Parse(value.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    // a deleted role and a newer one that isn't deleted, so that the order by DeletedOn differs from the one by CreatedOn and ModifiedOn (the seeded data already has such users and people)
    private async Task AddItems()
    {
        await Send(HttpMethod.Delete, $"/v1/roles/{await Add("/v1/roles", new { name = "deleted-role" })}");
        await Add("/v1/roles", new { name = "after-the-deleted-role" });

        // the api can't add these, and other tests count the seeded ones
        await using (var scope = Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            dbContext.Labels.Add(new Label { Id = dbContext.CreateSequentialGuid(), Name = "another-label" });
            // with other dates than the seeded one, which completed, so that the order of missing ones is checked too
            var startedOn = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            dbContext.Processes.Add(new Process { Id = dbContext.CreateSequentialGuid(), Name = "process that didn't start" });
            dbContext.Processes.Add(new Process { Id = dbContext.CreateSequentialGuid(), FailedOn = startedOn.AddHours(1), Message = "error", Name = "process that failed", StartedOn = startedOn });
            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        async Task<string> Add(string uri, object content) => (await Send(HttpMethod.Post, uri, content)).Message.Headers.GetValues("Entity-Id").Single();
    }

    private async Task<List<JsonNode>> GetAll(string uri, int pageSize)
    {
        var all = new List<JsonNode>();
        while (true)
        {
            var page = JsonNode.Parse((await Send(HttpMethod.Get, $"{uri}Count={pageSize}&StartIndex={all.Count}")).Content!)!["items"]!.AsArray();
            if (page.Count == 0) return all;
            all.AddRange(page.Select(x => x!));
        }
    }

    private async Task<StringHttpResponse> Send(HttpMethod method, string uri, object? content = null)
    {
        var request = new FluentHttpRequest(method, uri);
        if (content != null) request.SetJsonContent(content);
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output);
        response.Message.IsSuccessStatusCode.Should().BeTrue(because: $"{method} {uri}");
        return response;
    }
}
