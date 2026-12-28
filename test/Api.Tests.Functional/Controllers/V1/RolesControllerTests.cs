using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.Authorization;
using Desic.Application.Roles;
using Desic.Application.Roles.ChangePermissions;
using Desic.Application.Roles.Create;
using Desic.Application.Roles.List;
using Desic.Application.Roles.Update;
using Desic.Application.Users;
using Desic.Application.Users.Register;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Domain.UserPermissions;
using Desic.Domain.UserRoles;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text.Json;

namespace Desic.Api.Tests.Functional.Controllers.V1;

public class RolesControllerTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    private const string RequestUri = "/v1/roles";

    [Fact]
    public async Task ListPermissions_Status200WithAllPermissionsAndDescriptions()
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ListPermissionsResult>(request: new FluentHttpRequest(HttpMethod.Get, "/v1/permissions"), output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Items.Select(x => x.Key).Should().Equal(Permissions.All.Order(StringComparer.Ordinal));
        response.Content.Items.Single(x => x.Key == Permissions.People.Delete).Description.Should().Be("Delete people who have no user");
    }

    [Fact]
    public async Task List_FilteredByName_Status200WithRole()
    {
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ListRolesResult>(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?name={SystemRoles.Administrator.Name}&orderBy=Name&asc=false"), output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Items.Should().ContainSingle().Which.Id.Should().Be(SystemRoles.Administrator.Id);
    }

    [Fact]
    public async Task List_OrderedByModifiedOnDescending_NewestFirstWithCreatedAndModified()
    {
        var name = "list-created-and-modified";
        (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new CreateRole { Name = name }), output: Output)).StatusCode.Should().Be(HttpStatusCode.Created);

        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ListRolesResult>(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?orderBy=ModifiedOn&asc=false"), output: Output);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Items.Select(x => x.Modified.On).Should().BeInDescendingOrder();
        var role = response.Content.Items.Single(x => x.Name == name);
        role.Created.On.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        role.Modified.On.Should().Be(role.Created.On);
        role.Created.By.Id.Should().Be(TestUsers.User01Active.Id);
        role.Modified.By.Type.Key.Should().Be("user");
    }

    [Fact]
    public async Task List_OrderedByNameMatchAndName_RoleWithExactlyTheTextFirst()
    {
        foreach (var name in new[] { "A helpdesk", "B helpdesk", "C helpdesk", "D helpdesk", "E helpdesk", "Helpdesk managers", "Helpdesk" })
            (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new CreateRole { Name = name }), output: Output)).StatusCode.Should().Be(HttpStatusCode.Created);

        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ListRolesResult>(request: new FluentHttpRequest(HttpMethod.Get, $"{RequestUri}?NameContains=HELPDESK&OrderBy=NameMatch&OrderBy=Name&Count=5"), output: Output);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content!.Items.Select(x => x.Name).Should().Equal("Helpdesk", "Helpdesk managers", "A helpdesk", "B helpdesk", "C helpdesk");
    }

    [Fact]
    public async Task List_InvalidOrdering_Status400() => (await Send(HttpMethod.Get, $"{RequestUri}?orderBy=Name&asc=true&asc=false")).Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Create_AddAndRemovePermissionThenDelete_RoleChangedByCallingUser()
    {
        // create
        var request = new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new CreateRole { Name = "lifecycle" }).AddHeader("Prefer", "return=representation");
        var created = await HttpClient.SendAsyncAndReadResponseAsJson<RoleModel>(request: request, output: Output);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        created.Content!.Created.By.Id.Should().Be(TestUsers.User01Active.Id);
        created.Content.IsSystem.Should().BeFalse();
        var roleUri = created.Message.Headers.Location!.OriginalString;
        roleUri.Should().Be($"/v1/roles/{created.Content.Id}");

        // add and remove permission
        var permissionUri = $"{roleUri}/permissions/{Permissions.Countries.Read}";
        (await Send(HttpMethod.Put, permissionUri)).Should().Be(HttpStatusCode.NoContent);
        (await GetRole(roleUri)).Permissions.Should().Equal(Permissions.Countries.Read);
        (await Send(HttpMethod.Delete, permissionUri)).Should().Be(HttpStatusCode.NoContent);
        (await GetRole(roleUri)).Permissions.Should().BeEmpty();

        // delete
        (await Send(HttpMethod.Delete, roleUri)).Should().Be(HttpStatusCode.NoContent);
        (await Send(HttpMethod.Get, roleUri)).Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Get_Administrator_Status200WithSystemRole() => (await GetRole($"{RequestUri}/{SystemRoles.Administrator.Id}")).IsSystem.Should().BeTrue();

    [Theory]
    [InlineData(" invalid")]
    [InlineData("invalid\u200B")] // invisible
    public async Task Create_InvalidName_Status400KeyedByName(string name)
    {
        var request = new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new CreateRole { Name = name });
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ValidationProblemDetails>(request: request, output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content!.Errors.Should().ContainKey(nameof(CreateRole.Name));
    }

    [Fact]
    public async Task Update_ETagsFromPreviousResponses_Status200WithRenamedRoleAndNewETag()
    {
        // arrange
        var (roleUri, etagCreated) = await Create("update-valid");
        (await Send(HttpMethod.Put, $"{roleUri}/permissions/{Permissions.Countries.Read}")).Should().Be(HttpStatusCode.NoContent); // changes the ETag
        var etag = await GetETag(roleUri);
        etag.Should().NotBe(etagCreated);

        // act
        var responseFirst = await Update<RoleModel>(roleUri, "update-valid-first", etag);
        var responseSecond = await Update<RoleModel>(roleUri, "update-valid-second", responseFirst.Message.Headers.ETag!.ToString());
        var responseGet = await HttpClient.SendAsyncAndReadResponseAsJson<RoleModel>(request: new FluentHttpRequest(HttpMethod.Get, roleUri), output: Output);

        // assert
        responseFirst.StatusCode.Should().Be(HttpStatusCode.OK);
        responseFirst.Content!.Name.Should().Be("update-valid-first");
        responseSecond.StatusCode.Should().Be(HttpStatusCode.OK);
        responseGet.Content.Should().BeEquivalentTo(responseSecond.Content);
        (responseGet.Content.Name, responseGet.Content.Permissions.Single(), responseGet.Content.Modified.By.Id).Should().Be(("update-valid-second", Permissions.Countries.Read, TestUsers.User01Active.Id));
        responseGet.Message.Headers.ETag.Should().Be(responseSecond.Message.Headers.ETag);
    }

    [Fact]
    public async Task Update_OutdatedETag_Status412AndFirstChangeKept()
    {
        // arrange
        var (roleUri, etag) = await Create("update-outdated");
        (await Update<RoleModel>(roleUri, "update-outdated-first", etag)).StatusCode.Should().Be(HttpStatusCode.OK);

        // act
        var response = await Update<ProblemDetails>(roleUri, "update-outdated-second", etag);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        (await GetRole(roleUri)).Name.Should().Be("update-outdated-first");
    }

    // otherwise someone could rename a role without knowing what it allows now
    [Fact]
    public async Task Update_ETagFromBeforePermissionWasAddedOrRemoved_Status412AndNotRenamed()
    {
        // arrange
        var (roleUri, etagCreated) = await Create("update-permissions");
        var permissionUri = $"{roleUri}/permissions/{Permissions.Countries.Read}";

        // act and assert
        (await Send(HttpMethod.Put, permissionUri)).Should().Be(HttpStatusCode.NoContent);
        (await Update<ProblemDetails>(roleUri, "update-permissions-new", etagCreated)).StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        var etagAdded = await GetETag(roleUri);
        (await Send(HttpMethod.Put, permissionUri)).Should().Be(HttpStatusCode.NoContent); // no change
        (await GetETag(roleUri)).Should().Be(etagAdded);
        (await Send(HttpMethod.Delete, permissionUri)).Should().Be(HttpStatusCode.NoContent);
        (await Update<ProblemDetails>(roleUri, "update-permissions-new", etagAdded)).StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        (await GetRole(roleUri)).Name.Should().Be("update-permissions");
    }

    [Fact]
    public async Task Update_NoIfMatchHeader_Status428()
    {
        var (roleUri, _) = await Create("update-no-if-match");
        (await Update<ProblemDetails>(roleUri, "update-no-if-match-new", etag: null)).StatusCode.Should().Be(HttpStatusCode.PreconditionRequired);
    }

    [Theory]
    [InlineData("update-invalid", "invalid\u200B", HttpStatusCode.BadRequest)] // invisible
    [InlineData("update-exists", "administrator", HttpStatusCode.Conflict)]
    public async Task Update_InvalidOrExistingName_ExpectedStatus(string name, string newName, HttpStatusCode expectedStatusCode)
    {
        var (roleUri, etag) = await Create(name);
        (await Update<ProblemDetails>(roleUri, newName, etag)).StatusCode.Should().Be(expectedStatusCode);
    }

    [Fact]
    public async Task Update_Administrator_Status409()
    {
        var roleUri = $"{RequestUri}/{SystemRoles.Administrator.Id}";
        var get = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, roleUri), output: Output);
        (await Update<ProblemDetails>(roleUri, "other", get.Message.Headers.ETag!.ToString())).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    // people choose a role by its name, so by exchanging the names of two roles someone could make an administrator give them the strong one
    [Fact]
    public async Task Update_CallerDoesNotHaveAllPermissionsOfRole_Status403WithMissingOnesAndNotRenamed()
    {
        // arrange
        const string subject = "role-renamer";
        var user = await Register(subject);
        await Save(dbContext => dbContext.UserPermissions.AddRange(new[] { Permissions.Countries.Read, Permissions.Roles.Manage, Permissions.Roles.Read }.Select(x => new UserPermission { Id = dbContext.CreateSequentialGuid(), Permission = x, UserId = user.Id })));
        var (roleUri, _) = await Create("strong");
        (await Send(HttpMethod.Put, $"{roleUri}/permissions/{Permissions.Countries.Read}")).Should().Be(HttpStatusCode.NoContent);

        // act: with the ETag of this moment, so that the permissions are the only reason to refuse it
        var allowed = await Update<RoleModel>(roleUri, "still-weak", await GetETag(roleUri), subject);
        (await Send(HttpMethod.Put, $"{roleUri}/permissions/{Permissions.Users.Delete}")).Should().Be(HttpStatusCode.NoContent);
        var refused = await Update<ProblemDetails>(roleUri, "harmless", await GetETag(roleUri), subject);

        // assert
        allowed.StatusCode.Should().Be(HttpStatusCode.OK);
        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        refused.Content!.Type.Should().Be(ProblemTypes.PermissionRequired);
        refused.Content.Detail.Should().EndWith($"missing: {Permissions.Users.Delete}");
        (await GetRole(roleUri)).Name.Should().Be("still-weak");
    }

    [Fact]
    public async Task Create_ExistingName_Status409()
    {
        var request = new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new CreateRole { Name = SystemRoles.Administrator.Name });
        (await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Delete_UserHasRole_Status409()
    {
        // arrange
        var roleUri = await AddRole("has-user");
        await Save(dbContext => dbContext.UserRoles.Add(new UserRole { Id = dbContext.CreateSequentialGuid(), RoleId = GetId(roleUri), UserId = TestUsers.User04Active.Id }));

        // act and assert
        (await Send(HttpMethod.Delete, roleUri)).Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task AddPermission_UnknownPermission_Status404() => (await Send(HttpMethod.Put, $"{await AddRole("unknown-permission")}/permissions/unknown")).Should().Be(HttpStatusCode.NotFound);

    // a user who can manage roles must not be able to give themselves everything through a role they have
    [Fact]
    public async Task AddPermission_CallerDoesNotHavePermission_Status403WithProblemTypeAndNothingGained()
    {
        // arrange
        const string subject = "role-manager";
        var token = TestTokens.Create(subject: subject);
        var user = await Register(subject);
        var roleUri = await AddRole("own-role");
        await Save(dbContext =>
        {
            dbContext.UserPermissions.Add(new UserPermission { Id = dbContext.CreateSequentialGuid(), Permission = Permissions.Roles.Manage, UserId = user.Id });
            dbContext.UserRoles.Add(new UserRole { Id = dbContext.CreateSequentialGuid(), RoleId = GetId(roleUri), UserId = user.Id });
        });

        // act
        var request = new FluentHttpRequest(HttpMethod.Put, $"{roleUri}/permissions/{Permissions.Users.ManageAccess}").SetAuthorizationHeader("Bearer", token);
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content!.Type.Should().Be(ProblemTypes.PermissionRequired);
        response.Content.Detail.Should().Contain(Permissions.Users.ManageAccess);
        (await GetRole(roleUri)).Permissions.Should().BeEmpty();
    }

    [Fact]
    public async Task ChangePermissions_AddedAndRemoved_Status204UntilETagIsOutdated()
    {
        // arrange
        var (roleUri, etag) = await Create("change-permissions", Permissions.Countries.Read);

        // act
        var changed = await ChangePermissions(roleUri, new ChangeRolePermissions { AddPermissions = [Permissions.Labels.Read, Permissions.People.Read], RemovePermissions = [Permissions.Countries.Read] }, etag);
        var outdated = await ChangePermissions(roleUri, new ChangeRolePermissions { AddPermissions = [Permissions.Users.Read] }, etag);

        // assert
        changed.StatusCode.Should().Be(HttpStatusCode.NoContent);
        outdated.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        (await GetRole(roleUri)).Permissions.Should().Equal(Permissions.Labels.Read, Permissions.People.Read);
        (await GetETag(roleUri)).Should().NotBe(etag);
    }

    // the attributes let this caller through and the ETag is the current one, so only the rule about what someone can give out is left
    [Fact]
    public async Task ChangePermissionsAndCreate_CallerDoesNotHaveOneOfThem_Status403WithMissingOneAndNothingSaved()
    {
        // arrange
        const string subject = "role-changer";
        var user = await Register(subject);
        await Save(dbContext => dbContext.UserPermissions.AddRange(new[] { Permissions.Countries.Read, Permissions.Roles.Manage, Permissions.Roles.Read }.Select(x => new UserPermission { Id = dbContext.CreateSequentialGuid(), Permission = x, UserId = user.Id })));
        var (roleUri, etag) = await Create("changed-by-manager", Permissions.Labels.Read);
        string[] permissions = [Permissions.Countries.Read, Permissions.Users.ManageAccess];

        // act
        var changed = await ChangePermissions(roleUri, new ChangeRolePermissions { AddPermissions = permissions, RemovePermissions = [Permissions.Labels.Read] }, etag, subject);
        var created = await SendCreate<ProblemDetails>("created-by-manager", permissions, subject);

        // assert
        foreach (var response in new[] { changed, (created.StatusCode, created.Content) })
        {
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            response.Content!.Type.Should().Be(ProblemTypes.PermissionRequired);
            response.Content.Detail.Should().EndWith($"missing: {Permissions.Users.ManageAccess}");
        }
        (await GetRole(roleUri)).Permissions.Should().Equal(Permissions.Labels.Read);
        (await SendCreate<RoleModel>("created-by-manager", [Permissions.Countries.Read], subject)).Content!.Permissions.Should().Equal(Permissions.Countries.Read); // so the name was still free
        (await ChangePermissions(roleUri, new ChangeRolePermissions { AddPermissions = [Permissions.Countries.Read], RemovePermissions = [Permissions.Labels.Read] }, etag, subject)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ChangePermissions_Administrator_Status409WithProblemType()
    {
        var roleUri = $"{RequestUri}/{SystemRoles.Administrator.Id}";
        var response = await ChangePermissions(roleUri, new ChangeRolePermissions { RemovePermissions = [Permissions.Users.Read] }, await GetETag(roleUri));
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        response.Content!.Type.Should().Be(ProblemTypes.SystemRole);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.PreconditionRequired)]
    [InlineData("*", HttpStatusCode.BadRequest)]
    [InlineData("\"a0000000-0000-0000-0000-000000000001\"", HttpStatusCode.PreconditionFailed)]
    public async Task ChangePermissions_OtherIfMatch_ExpectedStatus(string? ifMatch, HttpStatusCode expectedStatusCode)
        => (await ChangePermissions(await AddRole($"if-match-{(int)expectedStatusCode}"), new ChangeRolePermissions(), ifMatch)).StatusCode.Should().Be(expectedStatusCode);

    [Theory]
    [InlineData("""{ "addPermissions": ["users.read", "unknown"] }""", "AddPermissions[1]")]
    [InlineData("""{ "removePermissions": null }""", "RemovePermissions")]
    [InlineData("""{ "addPermissions": ["users.read"], "removePermissions": ["users.read"] }""", "RemovePermissions")]
    public async Task ChangePermissions_InvalidBody_Status400KeyedByPlace(string body, string key)
    {
        var (roleUri, etag) = await Create($"invalid-{Guid.CreateVersion7()}");
        var request = new FluentHttpRequest(HttpMethod.Post, $"{roleUri}/permissions/changes").SetJsonContent(JsonDocument.Parse(body).RootElement).AddHeader(Headers.Keys.IfMatch, etag);
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ValidationProblemDetails>(request: request, output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content!.Errors.Should().ContainKey(key);
    }

    [Theory]
    [InlineData("""{ "name": "invalid-permissions", "permissions": ["unknown"] }""", "Permissions[0]")]
    [InlineData("""{ "name": "invalid-permissions", "permissions": null }""", "Permissions")]
    public async Task Create_InvalidPermissions_Status400KeyedByPlace(string body, string key)
    {
        var request = new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(JsonDocument.Parse(body).RootElement);
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ValidationProblemDetails>(request: request, output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content!.Errors.Should().ContainKey(key);
    }

    private async Task<(HttpStatusCode StatusCode, ProblemDetails? Content)> ChangePermissions(string roleUri, ChangeRolePermissions changes, string? etag, string? subject = null)
    {
        var request = new FluentHttpRequest(HttpMethod.Post, $"{roleUri}/permissions/changes").SetJsonContent(changes);
        if (etag != null) request.AddHeader(Headers.Keys.IfMatch, etag);
        if (subject != null) request.SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output);
        return (response.StatusCode, string.IsNullOrEmpty(response.Content) ? null : JsonSerializer.Deserialize<ProblemDetails>(response.Content, JsonSerializerOptions.Web)); // a 204 has no content
    }

    private Task<ObjectHttpResponse<T>> SendCreate<T>(string name, string[] permissions, string subject)
    {
        var request = new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new CreateRole { Name = name, Permissions = permissions }).AddHeader(Headers.Keys.Prefer, "return=representation").SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        return HttpClient.SendAsyncAndReadResponseAsJson<T>(request: request, output: Output);
    }

    private async Task<string> AddRole(string name) => (await Create(name)).RoleUri;

    private async Task<(string RoleUri, string ETag)> Create(string name, params string[] permissions)
    {
        var request = new FluentHttpRequest(HttpMethod.Post, RequestUri).SetJsonContent(new CreateRole { Name = name, Permissions = permissions });
        var headers = (await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output)).Message.Headers;
        return (headers.Location!.OriginalString, headers.ETag!.ToString());
    }

    private async Task<UserModel> Register(string subject)
    {
        var request = new FluentHttpRequest(HttpMethod.Post, "/v1/me").SetJsonContent(new RegisterUser { Username = subject }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        return (await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: request, output: Output)).Content!;
    }

    private Task<ObjectHttpResponse<T>> Update<T>(string roleUri, string name, string? etag, string? subject = null)
    {
        var request = new FluentHttpRequest(HttpMethod.Put, roleUri).SetJsonContent(new UpdateRole { Name = name });
        if (etag != null) request.AddHeader(Headers.Keys.IfMatch, etag);
        if (subject != null) request.SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        return HttpClient.SendAsyncAndReadResponseAsJson<T>(request: request, output: Output);
    }

    private async Task<string> GetETag(string roleUri) => (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, roleUri), output: Output)).Message.Headers.ETag!.ToString();

    private static Guid GetId(string roleUri) => Guid.Parse(roleUri.Split('/')[^1]);

    private async Task<RoleModel> GetRole(string roleUri) => (await HttpClient.SendAsyncAndReadResponseAsJson<RoleModel>(request: new FluentHttpRequest(HttpMethod.Get, roleUri), output: Output)).Content!;

    private async Task Save(Action<ApplicationDbContext> change)
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        change(dbContext);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<HttpStatusCode> Send(HttpMethod method, string requestUri) => (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(method, requestUri), output: Output)).StatusCode;
}
