using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.Roles.Create;
using Desic.Application.Users;
using Desic.Application.Users.Access;
using Desic.Application.Users.Access.Change;
using Desic.Application.Users.Register;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Text.Json;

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

    [Fact]
    public async Task Change_SeveralGivenAndTakenAway_AppliesFromNextRequestWithNewETag()
    {
        // arrange
        const string subject = "change-several";
        var userUri = await Register(subject);
        var roleId = await AddRole("change-several", Permissions.People.Read);
        var etag = await GetETag(userUri);

        // act and assert
        var given = await Change(userUri, new ChangeUserAccess { AddRoleIds = [roleId], AddPermissions = [Permissions.Countries.Read, Permissions.Labels.Read] }, etag);
        given.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await GetAccess(userUri)).Permissions.Should().Equal(Permissions.Countries.Read, Permissions.Labels.Read, Permissions.People.Read);
        foreach (var uri in new[] { CountriesUri, "/v1/people" }) (await Send(HttpMethod.Get, uri, subject)).Should().Be(HttpStatusCode.OK, because: uri);

        (await Change(userUri, new ChangeUserAccess { RemoveRoleIds = [roleId] }, etag)).StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        var taken = await Change(userUri, new ChangeUserAccess { RemoveRoleIds = [roleId], RemovePermissions = [Permissions.Countries.Read] }, await GetETag(userUri));
        taken.StatusCode.Should().Be(HttpStatusCode.NoContent);
        foreach (var uri in new[] { CountriesUri, "/v1/people" }) (await Send(HttpMethod.Get, uri, subject)).Should().Be(HttpStatusCode.Forbidden, because: uri);
        (await GetAccess(userUri)).Permissions.Should().Equal(Permissions.Labels.Read);
    }

    // the attributes let this caller through and the ETag is the current one, so only the rule about what someone can give out is left
    [Fact]
    public async Task Change_AccessManagerGivesThemselvesMoreAmongAllowedChanges_Status403WithMissingOneAndNothingSaved()
    {
        // arrange
        const string subject = "change-manager";
        var userUri = await Register(subject);
        string[] own = [Permissions.Users.ManageAccess, Permissions.Users.ReadAccess];
        foreach (var permission in own) (await Send(HttpMethod.Put, $"{userUri}/permissions/{permission}")).Should().Be(HttpStatusCode.NoContent);
        var (harmless, strong) = (await AddRole("change-harmless"), await AddRole("change-strong", Permissions.Users.Create));

        foreach (var (changes, detail) in new[]
        {
            (new ChangeUserAccess { AddRoleIds = [harmless], AddPermissions = [Permissions.Users.ReadAccess, Permissions.Users.Create] }, $"*missing: {Permissions.Users.Create}"),
            (new ChangeUserAccess { AddRoleIds = [harmless, strong] }, $"*missing: {Permissions.Users.Create}"),
            (new ChangeUserAccess { AddRoleIds = [harmless, SystemRoles.Administrator.Id] }, "Only administrators*"),
        })
        {
            // act
            var response = await Change(userUri, changes, await GetETag(userUri), subject);

            // assert
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            response.Content!.Type.Should().Be(ProblemTypes.PermissionRequired);
            response.Content.Detail.Should().Match(detail);
        }
        var access = await GetAccess(userUri);
        access.Permissions.Should().Equal(own);
        access.Roles.Should().BeEmpty();
        (await Change(userUri, new ChangeUserAccess { AddRoleIds = [harmless] }, await GetETag(userUri), subject)).StatusCode.Should().Be(HttpStatusCode.NoContent); // so they can use this request
    }

    [Fact]
    public async Task Change_LastAdministratorRemovesThemselves_Status409WithProblemTypeAndNothingSaved()
    {
        var userUri = $"/v1/users/{TestUsers.User01Active.Id}";
        var response = await Change(userUri, new ChangeUserAccess { AddPermissions = [Permissions.Countries.Read], RemoveRoleIds = [SystemRoles.Administrator.Id] }, await GetETag(userUri));
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        response.Content!.Type.Should().Be(ProblemTypes.LastAdministrator);
        (await GetAccess(userUri)).DirectPermissions.Should().BeEmpty();
    }

    [Theory]
    [InlineData("""{ "addPermissions": ["users.read", "unknown"] }""", "AddPermissions[1]")]
    [InlineData("""{ "addPermissions": null }""", "AddPermissions")]
    [InlineData("""{ "addPermissions": [null] }""", "AddPermissions[0]")]
    [InlineData("""{ "addRoleIds": ["a0000000-0000-0000-0000-000000000001"] }""", "AddRoleIds[0]")]
    [InlineData("""{ "addRoleIds": ["x"] }""", "$.addRoleIds[0]")]
    [InlineData("""{ "removeRoleIds": [null] }""", "$.removeRoleIds[0]")]
    [InlineData("""{ "addPermissions": ["users.read"], "removePermissions": ["users.read"] }""", "RemovePermissions")]
    public async Task Change_InvalidBody_Status400KeyedByPlace(string body, string key)
    {
        // arrange
        var userUri = $"/v1/users/{TestUsers.User04Active.Id}";
        var request = new FluentHttpRequest(HttpMethod.Post, $"{userUri}/access/changes").SetJsonContent(JsonDocument.Parse(body).RootElement).AddHeader(Headers.Keys.IfMatch, await GetETag(userUri));

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ValidationProblemDetails>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content!.Errors.Should().ContainKey(key);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.PreconditionRequired)]
    [InlineData("*", HttpStatusCode.BadRequest)]
    [InlineData("\"a0000000-0000-0000-0000-000000000001\"", HttpStatusCode.PreconditionFailed)]
    public async Task Change_OtherIfMatch_ExpectedStatus(string? ifMatch, HttpStatusCode expectedStatusCode)
        => (await Change($"/v1/users/{TestUsers.User04Active.Id}", new ChangeUserAccess(), ifMatch)).StatusCode.Should().Be(expectedStatusCode);

    [Fact]
    public async Task Change_UnknownUser_Status404WithProblemType()
    {
        var response = await Change("/v1/users/a0000000-0000-0000-0000-000000000001", new ChangeUserAccess { AddRoleIds = [Guid.CreateVersion7()] }, $"\"{Guid.Empty}\"");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content!.Type.Should().Be(ProblemTypes.UserNotFound);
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
        var changes = new ChangeUserAccess { RemovePermissions = [Permissions.Countries.Read] };
        var etag = await GetETag(userUri);

        // act and assert
        foreach (var subject in new[] { "access-reader", "access-changer" }) // changing several at once takes both, because it needs the ETag
            (await Change(userUri, changes, etag, subject)).StatusCode.Should().Be(HttpStatusCode.Forbidden, because: subject);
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
        response.Message.Headers.ETag.Should().BeNull(); // only for changing the access of a user
    }

    private async Task<Guid> AddRole(string name, params string[] permissions)
    {
        var created = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Post, "/v1/roles").SetJsonContent(new CreateRole { Name = name }), output: Output);
        var id = created.Message.Headers.GetValues(Headers.Keys.EntityId).Single();
        foreach (var permission in permissions) (await Send(HttpMethod.Put, $"/v1/roles/{id}/permissions/{permission}")).Should().Be(HttpStatusCode.NoContent);
        return Guid.Parse(id);
    }

    private async Task<(HttpStatusCode StatusCode, ProblemDetails? Content)> Change(string userUri, ChangeUserAccess changes, string? ifMatch, string subject = TestTokens.SubjectActiveUser)
    {
        var request = new FluentHttpRequest(HttpMethod.Post, $"{userUri}/access/changes").SetJsonContent(changes).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        if (ifMatch != null) request.AddHeader(Headers.Keys.IfMatch, ifMatch);
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output);
        return (response.StatusCode, string.IsNullOrEmpty(response.Content) ? null : JsonSerializer.Deserialize<ProblemDetails>(response.Content, JsonSerializerOptions.Web)); // a 204 has no content
    }

    private async Task<string> GetETag(string userUri)
        => (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, $"{userUri}/access"), output: Output)).Message.Headers.ETag!.ToString();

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
