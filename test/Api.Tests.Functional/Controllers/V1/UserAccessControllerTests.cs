using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.Roles.Create;
using Desic.Application.Users;
using Desic.Application.Users.Access;
using Desic.Application.Users.Register;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using System.Net;

namespace Desic.Api.Tests.Functional.Controllers.V1;

// everything is done through the api, with the default login (the only administrator) giving out access
public class UserAccessControllerTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    private const string CountriesUri = "/v1/iso3166-countries";
    private static readonly string _administratorRoleUri = $"roles/{SystemRoles.Administrator.Id}";

    [Fact]
    public async Task Permission_GivenAndTakenAway_AppliesImmediately()
    {
        // arrange
        const string subject = "direct-permission";
        var userUri = await Register(subject);
        var permissionUri = $"{userUri}/permissions/{Permissions.Countries.Read}";
        (await Send(HttpMethod.Get, CountriesUri, subject)).Should().Be(HttpStatusCode.Forbidden);

        // act and assert
        (await Send(HttpMethod.Put, permissionUri)).Should().Be(HttpStatusCode.NoContent);
        var access = await GetAccess(userUri);
        access.DirectPermissions.Should().Equal(Permissions.Countries.Read);
        access.Username.Should().Be(subject);
        (await Send(HttpMethod.Get, CountriesUri, subject)).Should().Be(HttpStatusCode.OK);

        (await Send(HttpMethod.Delete, permissionUri)).Should().Be(HttpStatusCode.NoContent);
        (await Send(HttpMethod.Get, CountriesUri, subject)).Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AdministratorRole_GivenAndTakenAway_AppliesImmediately()
    {
        // arrange
        const string subject = "second-administrator";
        var userUri = await Register(subject);

        // act and assert
        (await Send(HttpMethod.Put, $"{userUri}/{_administratorRoleUri}")).Should().Be(HttpStatusCode.NoContent);
        (await GetAccess(userUri)).Roles.Should().ContainSingle().Which.Name.Should().Be(SystemRoles.Administrator.Name);
        (await Send(HttpMethod.Get, CountriesUri, subject)).Should().Be(HttpStatusCode.OK);

        (await Send(HttpMethod.Delete, $"{userUri}/{_administratorRoleUri}")).Should().Be(HttpStatusCode.NoContent);
        (await Send(HttpMethod.Get, CountriesUri, subject)).Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AdministratorRole_LastAdministratorRemovesThemselves_Status409()
    {
        (await Send(HttpMethod.Delete, $"/v1/users/{TestUsers.User01Active.Id}/{_administratorRoleUri}")).Should().Be(HttpStatusCode.Conflict);
        (await Send(HttpMethod.Get, CountriesUri)).Should().Be(HttpStatusCode.OK);
    }

    // a user who can manage access must not be able to give themselves (or anyone else) more than they have
    [Fact]
    public async Task AccessManager_GivesThemselvesMore_Status403WithProblemTypeAndNothingGained()
    {
        // arrange
        const string subject = "access-manager";
        var userUri = await Register(subject);
        (await Send(HttpMethod.Put, $"{userUri}/permissions/{Permissions.Users.ManageAccess}")).Should().Be(HttpStatusCode.NoContent);

        foreach (var uri in new[] { $"{userUri}/permissions/{Permissions.Users.Create}", $"{userUri}/{_administratorRoleUri}" })
        {
            // act
            var request = new FluentHttpRequest(HttpMethod.Put, uri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
            var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: request, output: Output);

            // assert
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            response.Content!.Type.Should().Be(ProblemTypes.PermissionRequired);
        }
        (await GetAccess(userUri)).Permissions.Should().Equal(Permissions.Users.ManageAccess);
    }

    // seeing access and changing it are two permissions, and neither one includes the other
    [Fact]
    public async Task ReadAccessAndManageAccess_OnlyOneOfThem_OnlySeesOrOnlyChanges()
    {
        // arrange
        var userUri = await Register("access-of-someone");
        await Send(HttpMethod.Put, $"{userUri}/permissions/{Permissions.Countries.Read}");
        await RegisterWith("access-reader", Permissions.Users.Read, Permissions.Users.ReadAccess, Permissions.Countries.Read);
        await RegisterWith("access-changer", Permissions.Users.Read, Permissions.Users.ManageAccess, Permissions.Countries.Read);
        var reads = new[] { $"{userUri}/access", "/v1/users?Role=Administrator", $"/v1/users?RoleId={SystemRoles.Administrator.Id}" };
        var permissionUri = $"{userUri}/permissions/{Permissions.Countries.Read}";

        // act and assert
        foreach (var uri in reads)
        {
            (await Send(HttpMethod.Get, uri, "access-reader")).Should().Be(HttpStatusCode.OK, because: uri);
            (await Send(HttpMethod.Get, uri, "access-changer")).Should().Be(HttpStatusCode.Forbidden, because: uri);
        }
        foreach (var method in new[] { HttpMethod.Delete, HttpMethod.Put })
        {
            foreach (var uri in new[] { permissionUri, $"{userUri}/{_administratorRoleUri}" })
                (await Send(method, uri, "access-reader")).Should().Be(HttpStatusCode.Forbidden, because: $"{method} {uri}");
        }
        (await GetAccess(userUri)).DirectPermissions.Should().Equal(Permissions.Countries.Read);
        (await Send(HttpMethod.Delete, permissionUri, "access-changer")).Should().Be(HttpStatusCode.NoContent);
        (await GetAccess(userUri)).DirectPermissions.Should().BeEmpty();

        async Task RegisterWith(string subject, params string[] permissions)
        {
            var uri = await Register(subject);
            foreach (var permission in permissions) (await Send(HttpMethod.Put, $"{uri}/permissions/{permission}")).Should().Be(HttpStatusCode.NoContent);
        }
    }

    // someone without any permission sees their own access, and there is no way to ask for that of someone else
    [Theory]
    [InlineData("")]
    [InlineData("?id=")]
    [InlineData("?UserId=")]
    public async Task OwnAccess_IdOfSomeoneElseInAddress_StillOnlyTheirOwn(string query)
    {
        // arrange
        var subject = $"own-access-{Guid.CreateVersion7()}";
        var userUri = await Register(subject);
        var created = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Post, "/v1/roles").SetJsonContent(new CreateRole { Name = subject }), output: Output);
        (await Send(HttpMethod.Put, $"{userUri}/roles/{created.Message.Headers.GetValues(Headers.Keys.EntityId).Single()}")).Should().Be(HttpStatusCode.NoContent);
        var requestUri = $"/v1/me/access{(query.Length == 0 ? "" : query + TestUsers.User01Active.Id)}";

        // act
        var request = new FluentHttpRequest(HttpMethod.Get, requestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserAccessModel>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Username.Should().Be(subject);
        response.Content.Roles.Should().ContainSingle().Which.Name.Should().Be(subject);
        response.Content.Permissions.Should().BeEmpty();
        response.Content.Should().BeEquivalentTo(await GetAccess(userUri));
    }

    private async Task<UserAccessModel> GetAccess(string userUri)
        => (await HttpClient.SendAsyncAndReadResponseAsJson<UserAccessModel>(request: new FluentHttpRequest(HttpMethod.Get, $"{userUri}/access"), output: Output)).Content!;

    private async Task<string> Register(string subject)
    {
        var request = new FluentHttpRequest(HttpMethod.Post, "/v1/me").SetJsonContent(new RegisterUser { Username = subject }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        var user = (await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: request, output: Output)).Content!;
        return $"/v1/users/{user.Id}";
    }

    private async Task<HttpStatusCode> Send(HttpMethod method, string requestUri, string subject = TestTokens.SubjectActiveUser)
    {
        var request = new FluentHttpRequest(method, requestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        return (await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output)).StatusCode;
    }
}
