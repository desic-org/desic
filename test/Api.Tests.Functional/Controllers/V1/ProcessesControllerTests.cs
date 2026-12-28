using AwesomeAssertions;
using Desic.Application.Processes;
using Desic.Application.Processes.List;
using Desic.Domain.Processes;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using System.Net;
using System.Text.Json.Nodes;

namespace Desic.Api.Tests.Functional.Controllers.V1;

public class ProcessesControllerTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    private const string RequestUri = "/v1/processes";

    [Fact]
    public async Task List_FilteredAndOrdered_Status200WithSeedingProcess()
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ListProcessesResult>(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?status=completed&nameContains=SEED&startedOnMin=2020-01-01T00:00:00%2B01:00&orderBy=StartedOn&asc=false"), output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Items.Should().NotBeEmpty().And.OnlyContain(x => x.Status == ProcessStatus.Completed && x.EndedOn != null);
    }

    [Theory]
    [InlineData("Status=99", "Status")] // not a status, although it is a number
    [InlineData("Status=nonsense", "Status")]
    [InlineData("StartedOnMin=2026-12-09", "StartedOnMin")] // no time
    [InlineData("StartedOnMax=2026-12-09T15:05:00", "StartedOnMax")] // no offset
    public async Task List_InvalidFilter_Status400KeyedByFilter(string query, string expected)
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?{query}"), output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        JsonNode.Parse(response.Content!)!["errors"]!.AsObject().Should().ContainSingle().Which.Key.Should().Be(expected);
    }

    [Fact]
    public async Task Get_SeedingProcess_Status200WithSameValuesAsInListAndStatusByName()
    {
        var process = (await HttpClient.SendAsyncAndReadResponseAsJson<ListProcessesResult>(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?count=1"), output: Output)).Content!.Items.Single();

        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProcessModel>(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{process.Id}"), output: Output);
        var text = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{process.Id}"), output: Output);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Should().BeEquivalentTo(process);
        JsonNode.Parse(text.Content!)!["status"]!.GetValue<string>().Should().Be("Completed");
    }
}
