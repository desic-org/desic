using AwesomeAssertions;
using Desic.Domain.Roles;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using System.Net;
using System.Text.Json.Nodes;

namespace Desic.Api.Tests.Functional;

public class DeletedPropertyTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    public static TheoryData<string> Uris => new(
        "/v1/me",
        $"/v1/people/{TestUsers.User01Active.PersonId}",
        $"/v1/roles/{SystemRoles.Administrator.Id}",
        $"/v1/users/{TestUsers.User01Active.Id}");

    // the json itself, because reading it as a model can't tell the difference between null and absent
    [Theory, MemberData(nameof(Uris))]
    public async Task Get_ItemThatIsNotDeleted_NoDeletedInTheResponse(string uri)
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, uri), output: Output);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var item = JsonNode.Parse(response.Content!)!.AsObject();
        item.Should().ContainKeys("created", "modified").And.NotContainKey("deleted");
    }
}
