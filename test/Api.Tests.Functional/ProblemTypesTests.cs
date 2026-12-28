using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.Roles.Create;
using Desic.Application.Users.Register;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using System.Net;

namespace Desic.Api.Tests.Functional;

// callers tell errors with the same status code apart by their type; which error a use case returns is tested with the use case
public class ProblemTypesTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    private static readonly Guid _unknownId = new("a0000000-0000-0000-0000-000000000001");

    public static TheoryData<string, string, object?, HttpStatusCode, string> Requests => new()
    {
        { "PUT", $"/v1/users/{_unknownId}/roles/{SystemRoles.Administrator.Id}", null, HttpStatusCode.NotFound, ProblemTypes.UserNotFound },
        { "PUT", $"/v1/users/{TestUsers.User04Active.Id}/roles/{_unknownId}", null, HttpStatusCode.NotFound, ProblemTypes.RoleNotFound },
        { "PUT", $"/v1/users/{_unknownId}/permissions/{Permissions.Users.Read}", null, HttpStatusCode.NotFound, ProblemTypes.UserNotFound },
        { "PUT", $"/v1/users/{TestUsers.User04Active.Id}/permissions/unknown", null, HttpStatusCode.NotFound, ProblemTypes.PermissionNotFound },
        { "PUT", $"/v1/roles/{_unknownId}/permissions/{Permissions.Users.Read}", null, HttpStatusCode.NotFound, ProblemTypes.RoleNotFound },
        { "PUT", $"/v1/roles/{_unknownId}/permissions/unknown", null, HttpStatusCode.NotFound, ProblemTypes.PermissionNotFound },
        { "GET", $"/v1/entity-types/{_unknownId}", null, HttpStatusCode.NotFound, ProblemTypes.EntityTypeNotFound },
        { "GET", $"/v1/labels/{_unknownId}", null, HttpStatusCode.NotFound, ProblemTypes.LabelNotFound },
        { "GET", $"/v1/processes/{_unknownId}", null, HttpStatusCode.NotFound, ProblemTypes.ProcessNotFound },
        { "DELETE", $"/v1/people/{_unknownId}", null, HttpStatusCode.NotFound, ProblemTypes.PersonNotFound },
        { "DELETE", $"/v1/people/{TestUsers.User04Active.PersonId}", null, HttpStatusCode.Conflict, ProblemTypes.PersonHasUser },
        { "DELETE", $"/v1/roles/{SystemRoles.Administrator.Id}", null, HttpStatusCode.Conflict, ProblemTypes.SystemRole },
        { "DELETE", $"/v1/users/{TestUsers.User01Active.Id}", null, HttpStatusCode.Conflict, ProblemTypes.LastAdministrator },
        { "POST", "/v1/roles", new CreateRole { Name = SystemRoles.Administrator.Name }, HttpStatusCode.Conflict, ProblemTypes.RoleNameExists },
        { "POST", "/v1/me", new RegisterUser { Username = "registered-again" }, HttpStatusCode.Conflict, ProblemTypes.AlreadyRegistered },
    };

    [Theory]
    [MemberData(nameof(Requests), DisableDiscoveryEnumeration = true)]
    public async Task Request_ErrorWithSeveralReasons_TypeOfReason(string method, string requestUri, object? body, HttpStatusCode expectedStatusCode, string expectedType)
    {
        var request = new FluentHttpRequest(new HttpMethod(method), requestUri);
        if (body != null) request.SetJsonContent(body);

        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: request, output: Output);

        response.StatusCode.Should().Be(expectedStatusCode);
        response.Content!.Type.Should().Be(expectedType);
    }

    [Fact]
    public async Task Register_UsernameExists_OtherTypeThanLoginThatIsRegistered()
    {
        var request = new FluentHttpRequest(HttpMethod.Post, "/v1/me").SetJsonContent(new RegisterUser { Username = TestUsers.User01Active.Username })
            .SetAuthorizationHeader("Bearer", TestTokens.Create(subject: "username-exists"));

        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: request, output: Output);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        response.Content!.Type.Should().Be(ProblemTypes.UsernameExists);
    }
}
