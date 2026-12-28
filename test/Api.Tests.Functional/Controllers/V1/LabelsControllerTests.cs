using AwesomeAssertions;
using Desic.Application.Labels;
using Desic.Application.Labels.List;
using Desic.Domain.Labels;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using System.Net;

namespace Desic.Api.Tests.Functional.Controllers.V1;

public class LabelsControllerTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    private const string RequestUri = "/v1/labels";

    [Fact]
    public async Task List_FilteredAndOrdered_Status200WithLabel()
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ListLabelsResult>(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?nameContains=SYS&orderBy=ModifiedOn&asc=false&includeTotalCount=true"), output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Items.Should().ContainSingle().Which.Id.Should().Be(SystemLabels.System.Id);
        response.Content.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task List_InvalidOrdering_Status400()
        => (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?orderBy=Name&asc=true&asc=false"), output: Output)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Get_SeededLabel_Status200WithSameValuesAsInList()
    {
        var list = await HttpClient.SendAsyncAndReadResponseAsJson<ListLabelsResult>(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?id={SystemLabels.System.Id}"), output: Output);

        var response = await HttpClient.SendAsyncAndReadResponseAsJson<LabelModel>(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}/{SystemLabels.System.Id}"), output: Output);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Name.Should().Be(SystemLabels.System.Name);
        response.Content.Should().BeEquivalentTo(list.Content!.Items.Single());
    }
}
