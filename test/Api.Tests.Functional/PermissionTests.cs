using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.People.Create;
using Desic.Application.People.Update;
using Desic.Application.People.UpdateContactDetails;
using Desic.Application.Roles.ChangePermissions;
using Desic.Application.Roles.Create;
using Desic.Application.Roles.Update;
using Desic.Application.SystemStatuses.Update;
using Desic.Application.Users;
using Desic.Application.Users.Access.Change;
using Desic.Application.Users.Create;
using Desic.Application.Users.Current;
using Desic.Application.Users.Preferences.UpdateAppearance;
using Desic.Application.Users.Preferences.UpdateList;
using Desic.Application.Users.Register;
using Desic.Application.Users.Update;
using Desic.Domain.Authorization;
using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Extensions;
using Desic.Domain.Labels;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Desic.Domain.SystemStatuses;
using Desic.Domain.UserAppearances;
using Desic.Domain.UserPermissions;
using Desic.Domain.UserRoles;
using Desic.Infrastructure.Data;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.Routing.Template;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Reflection;

namespace Desic.Api.Tests.Functional;

public class PermissionTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output, authenticated: false), IClassFixture<SeededAppDatabase>
{
    private const string AdministratorRoleUri = "/v1/roles/00000009-0000-8000-8000-000000000001";
    private const string CountriesUri = "/v1/iso3166-countries";
    private const string DeletedPersonUri = "/v1/people/00000013-000f-8000-8000-000000000003";
    private const string DeletedUserUri = "/v1/users/00000005-000f-8000-8000-000000000003";
    private const string UnknownUserUri = "/v1/users/a0000000-0000-0000-0000-000000000001";
    private const string UnknownPersonUri = "/v1/people/a0000000-0000-0000-0000-000000000002";

    [Theory]
    [InlineData("GET", CountriesUri, Permissions.Countries.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/entity-types", Permissions.EntityTypes.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/entity-types/00000002-0000-8000-8000-000000000000", Permissions.EntityTypes.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/labels", Permissions.Labels.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/labels/00000003-0000-8000-8000-000000000001", Permissions.Labels.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/people", Permissions.People.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/people/00000013-000f-8000-8000-000000000001", Permissions.People.Read, HttpStatusCode.OK)]
    [InlineData("POST", "/v1/people", Permissions.People.Create, HttpStatusCode.Created)]
    [InlineData("PUT", UnknownPersonUri, Permissions.People.Update, HttpStatusCode.NotFound)] // not found: allowed, but there is no such person
    [InlineData("PUT", $"{UnknownPersonUri}/contact-details", Permissions.People.Update, HttpStatusCode.NotFound)] // both permissions are needed
    [InlineData("PUT", $"{UnknownPersonUri}/contact-details", Permissions.People.ReadContactDetails, HttpStatusCode.NotFound)]
    [InlineData("DELETE", UnknownPersonUri, Permissions.People.Delete, HttpStatusCode.NotFound)]
    [InlineData("GET", "/v1/people?Deleted=include", Permissions.People.ReadDeleted, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/people?Deleted=only&DeletedOnMin=2000-01-01T00:00:00Z", Permissions.People.ReadDeleted, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/people?Deleted=include", Permissions.People.Read, HttpStatusCode.OK)] // both are needed
    [InlineData("GET", $"{DeletedPersonUri}?Deleted=include", Permissions.People.ReadDeleted, HttpStatusCode.OK)]
    [InlineData("GET", $"{UnknownPersonUri}?Deleted=include", Permissions.People.ReadDeleted, HttpStatusCode.NotFound)]
    [InlineData("GET", "/v1/processes", Permissions.Processes.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/processes/a0000000-0000-0000-0000-000000000003", Permissions.Processes.Read, HttpStatusCode.NotFound)] // the ids of processes aren't fixed
    [InlineData("PUT", "/v1/system-status", Permissions.System.ManageMode, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/users", Permissions.Users.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/users?Deleted=include", Permissions.Users.ReadDeleted, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/users?Deleted=only&OrderBy=DeletedOn&Asc=false", Permissions.Users.ReadDeleted, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/users?Deleted=include", Permissions.Users.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/users?Role=Administrator", Permissions.Users.ReadAccess, HttpStatusCode.OK)] // both are needed
    [InlineData("GET", "/v1/users?Role=Administrator", Permissions.Users.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/users?Role=Administrator&Deleted=include", Permissions.Users.ReadDeleted, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/users?RoleId=00000000-0000-0000-0000-000000000001", Permissions.Users.ReadAccess, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/users?RoleId=00000000-0000-0000-0000-000000000001", Permissions.Users.Read, HttpStatusCode.OK)]
    [InlineData("GET", $"{DeletedUserUri}?Deleted=include", Permissions.Users.ReadDeleted, HttpStatusCode.OK)]
    [InlineData("GET", $"{UnknownUserUri}?Deleted=include", Permissions.Users.ReadDeleted, HttpStatusCode.NotFound)]
    [InlineData("GET", "/v1/users/00000005-000f-8000-8000-000000000001", Permissions.Users.Read, HttpStatusCode.OK)]
    [InlineData("POST", "/v1/users", Permissions.Users.Create, HttpStatusCode.Created)]
    [InlineData("PUT", UnknownUserUri, Permissions.Users.Update, HttpStatusCode.NotFound)] // not found: allowed, but there is no such user
    [InlineData("DELETE", UnknownUserUri, Permissions.Users.Delete, HttpStatusCode.NotFound)]
    [InlineData("PUT", $"{UnknownUserUri}/disabled", Permissions.Users.Disable, HttpStatusCode.NotFound)]
    [InlineData("DELETE", $"{UnknownUserUri}/disabled", Permissions.Users.Disable, HttpStatusCode.NotFound)]
    [InlineData("GET", $"{UnknownUserUri}/access", Permissions.Users.ReadAccess, HttpStatusCode.NotFound)]
    [InlineData("POST", $"{UnknownUserUri}/access/changes", Permissions.Users.ManageAccess, HttpStatusCode.NotFound)] // both are needed, because it needs the ETag of the access
    [InlineData("POST", $"{UnknownUserUri}/access/changes", Permissions.Users.ReadAccess, HttpStatusCode.NotFound)]
    [InlineData("PUT", $"{UnknownUserUri}/permissions/{Permissions.Users.Read}", Permissions.Users.ManageAccess, HttpStatusCode.NotFound)]
    [InlineData("DELETE", $"{UnknownUserUri}/permissions/{Permissions.Users.Read}", Permissions.Users.ManageAccess, HttpStatusCode.NotFound)]
    [InlineData("PUT", $"{UnknownUserUri}/roles/00000009-0000-8000-8000-000000000001", Permissions.Users.ManageAccess, HttpStatusCode.NotFound)]
    [InlineData("DELETE", $"{UnknownUserUri}/roles/00000009-0000-8000-8000-000000000001", Permissions.Users.ManageAccess, HttpStatusCode.NotFound)]
    [InlineData("GET", "/v1/permissions", Permissions.Roles.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/roles", Permissions.Roles.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/roles?Deleted=include", Permissions.Roles.ReadDeleted, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/roles?Deleted=include", Permissions.Roles.Read, HttpStatusCode.OK)]
    [InlineData("GET", AdministratorRoleUri, Permissions.Roles.Read, HttpStatusCode.OK)]
    [InlineData("GET", $"{AdministratorRoleUri}?Deleted=include", Permissions.Roles.ReadDeleted, HttpStatusCode.OK)]
    [InlineData("POST", "/v1/roles", Permissions.Roles.Manage, HttpStatusCode.Created)]
    [InlineData("PUT", AdministratorRoleUri, Permissions.Roles.Manage, HttpStatusCode.Conflict)] // conflict: allowed, but this role can't be changed
    [InlineData("PUT", AdministratorRoleUri, Permissions.Roles.Read, HttpStatusCode.Conflict)] // both are needed, because the response has the permissions of the role
    [InlineData("DELETE", AdministratorRoleUri, Permissions.Roles.Manage, HttpStatusCode.Conflict)]
    [InlineData("POST", $"{AdministratorRoleUri}/permissions/changes", Permissions.Roles.Manage, HttpStatusCode.Conflict)] // both are needed, because it needs the ETag of the role
    [InlineData("POST", $"{AdministratorRoleUri}/permissions/changes", Permissions.Roles.Read, HttpStatusCode.Conflict)]
    [InlineData("PUT", $"{AdministratorRoleUri}/permissions/{Permissions.Users.Read}", Permissions.Roles.Manage, HttpStatusCode.Conflict)]
    [InlineData("DELETE", $"{AdministratorRoleUri}/permissions/{Permissions.Users.Read}", Permissions.Roles.Manage, HttpStatusCode.Conflict)]
    public async Task Request_PermissionRequired_Status403UntilGiven(string method, string requestUri, string permission, HttpStatusCode expectedStatusCode)
    {
        // arrange
        var subject = $"required-{Guid.CreateVersion7()}";
        var user = await Register(subject);
        await Save(dbContext => dbContext.UserPermissions.AddRange(Permissions.All.Except([permission]).Select(x => NewUserPermission(dbContext, user.Id, x)))); // every other permission

        // act
        var responseWithout = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: NewRequest(), output: Output);
        await Save(dbContext => dbContext.UserPermissions.Add(NewUserPermission(dbContext, user.Id, permission)));
        var responseWith = await HttpClient.SendAsyncAndReadResponseAsString(request: NewRequest(), output: Output);

        // assert
        responseWithout.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        responseWithout.Content.Should().NotBeNull();
        responseWithout.Content.Type.Should().Be(ProblemTypes.PermissionRequired);
        responseWithout.Content.Detail.Should().Contain(permission);
        responseWith.StatusCode.Should().Be(expectedStatusCode);

        FluentHttpRequest NewRequest()
        {
            var request = new FluentHttpRequest(new HttpMethod(method), requestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
            return (method, requestUri) switch
            {
                ("POST", "/v1/roles") => request.SetJsonContent(new CreateRole { Name = "created-with-permission" }),
                ("PUT", AdministratorRoleUri) => request.SetJsonContent(new UpdateRole { Name = "updated-with-permission" }).AddHeader(Headers.Keys.IfMatch, $"\"{Guid.Empty}\""),
                ("POST", $"{AdministratorRoleUri}/permissions/changes") => request.SetJsonContent(new ChangeRolePermissions()).AddHeader(Headers.Keys.IfMatch, $"\"{Guid.Empty}\""),
                ("POST", "/v1/people") => request.SetJsonContent(new CreatePerson { DisplayName = "Created With Permission" }),
                ("PUT", UnknownPersonUri) => request.SetJsonContent(new UpdatePerson { DisplayName = "Updated With Permission" }).AddHeader(Headers.Keys.IfMatch, $"\"{Guid.Empty}\""),
                ("PUT", $"{UnknownPersonUri}/contact-details") => request.SetJsonContent(new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [] }).AddHeader(Headers.Keys.IfMatch, $"\"{Guid.Empty}\""),
                ("PUT", "/v1/system-status") => request.SetJsonContent(new UpdateSystemStatus { Mode = SystemMode.Normal }),
                ("POST", "/v1/users") => request.SetJsonContent(new CreateUser { Username = "created-with-permission" }),
                ("PUT", UnknownUserUri) => request.SetJsonContent(new UpdateUser { Username = "updated-with-permission" }).AddHeader(Headers.Keys.IfMatch, $"\"{Guid.Empty}\""),
                ("POST", $"{UnknownUserUri}/access/changes") => request.SetJsonContent(new ChangeUserAccess()).AddHeader(Headers.Keys.IfMatch, $"\"{Guid.Empty}\""),
                _ => request,
            };
        }
    }

    // so that nobody forgets to add a new endpoint to the test above; it doesn't know the permissions that only the use case checks (e.g. for Deleted), so add those yourself
    [Fact]
    public void Endpoints_RequirePermission_EachPermissionHasARowInTheTestAbove()
    {
        // arrange
        var endpoints = Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .SelectMany(x => x.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [], (endpoint, method) => (Method: method, Pattern: endpoint.RoutePattern, Permissions: endpoint.Metadata.GetOrderedMetadata<RequirePermissionAttribute>().Select(x => x.Permission)))
            .ToList();
        var rows = typeof(PermissionTests).GetMethod(nameof(Request_PermissionRequired_Status403UntilGiven))!.GetCustomAttributes<InlineDataAttribute>()
            .Select(x => (Method: (string)x.Data[0]!, Path: ((string)x.Data[1]!).Split('?')[0], Permission: (string)x.Data[2]!));

        // act
        var required = endpoints.SelectMany(x => x.Permissions, (endpoint, permission) => $"{endpoint.Method} {endpoint.Pattern.RawText}: {permission}").ToList();
        var tested = rows.Select(x => $"{x.Method} {FindPattern(x.Method, x.Path).RawText}: {x.Permission}");

        // assert
        required.Should().HaveCountGreaterThan(35);
        required.Should().BeSubsetOf(tested, because: $"each of them needs a row in {nameof(Request_PermissionRequired_Status403UntilGiven)}");

        // the one that gets the request, also when another one matches too (e.g. users/{id} and users/something)
        RoutePattern FindPattern(string method, string path) => endpoints
            .Where(x => x.Method == method && new TemplateMatcher(TemplateParser.Parse(x.Pattern.RawText!), []).TryMatch(path, []))
            .MinBy(x => x.Pattern.InboundPrecedence).Pattern;
    }

    // every endpoint with the option Deleted, so a new one is checked without changing this test: without the permission to read the deleted items of this entity it is always a 403
    [Fact]
    public async Task Get_EveryEndpointWithDeleted_OnlyWithPermissionToReadDeleted()
    {
        // arrange
        var user = await Register("every-deleted");
        await Save(dbContext => dbContext.UserPermissions.AddRange(Permissions.All.Where(x => !x.EndsWith(".read-deleted", StringComparison.Ordinal)).Select(x => NewUserPermission(dbContext, user.Id, x))));
        var gets = (await GetOpenApiDocument()).Paths.Where(x => x.Value.Operations!.ContainsKey(HttpMethod.Get)).ToDictionary(x => x.Key, x => x.Value.Operations![HttpMethod.Get]);
        var paths = gets.Where(x => x.Value.Parameters?.Any(p => p.Name == "Deleted") == true).Select(x => x.Key).ToList();
        paths.Should().Contain(["/v1/people", "/v1/people/{id}", "/v1/roles", "/v1/roles/{id}", "/v1/users", "/v1/users/{id}"]);
        paths.Should().Contain(gets.Keys.Where(x => x.EndsWith('}') && paths.Contains(x[..x.LastIndexOf('/')])), because: "a single item needs the option as well when its list has it");

        // act and assert
        foreach (var path in paths)
        {
            var id = path.EndsWith('}') ? Guid.AllBitsSet.ToString() : null;
            var uri = id == null ? path : $"{path[..path.LastIndexOf('/')]}/{id}";
            (await Send(uri)).StatusCode.Should().NotBe(HttpStatusCode.Forbidden, because: uri);
            (await Send($"{uri}?Deleted=Exclude")).StatusCode.Should().NotBe(HttpStatusCode.Forbidden, because: uri);
            foreach (var deleted in new[] { "Include", "Only", "include", "1", "2" })
            {
                var response = await Send($"{uri}?Deleted={deleted}");
                response.StatusCode.Should().Be(HttpStatusCode.Forbidden, because: $"{uri}?Deleted={deleted}");
                response.Content!.Type.Should().Be(ProblemTypes.PermissionRequired);
                response.Content.Detail.Should().Be($"This requires the permission '{uri.Split('/')[2]}.read-deleted'", because: "it has to be the permission of this entity");
                Services.GetFakeLogCollector().GetSnapshot().Last(x => x.Message.StartsWith($"User {user.Id} ", StringComparison.Ordinal)).Message.Should().Contain("may not read deleted").And.EndWith($", id: {id ?? "(null)"})", because: uri);
            }
        }

        // a deleted user and one that never existed
        var (existing, unknown) = (await Send($"{DeletedUserUri}?Deleted=include"), await Send($"{UnknownUserUri}?Deleted=include"));
        (existing.StatusCode, existing.Content!.Detail, existing.Content.Title, existing.Content.Type).Should().Be((unknown.StatusCode, unknown.Content!.Detail, unknown.Content.Title, unknown.Content.Type));

        async Task<(HttpStatusCode StatusCode, ProblemDetails? Content)> Send(string requestUri)
        {
            var request = new FluentHttpRequest(HttpMethod.Get, requestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: "every-deleted"));
            var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: request, output: Output);
            return (response.StatusCode, response.Content);
        }
    }

    // reading deleted items is all that is possible with them, also for an administrator and with the option in the address
    [Theory]
    [InlineData("PUT", DeletedUserUri)]
    [InlineData("DELETE", DeletedUserUri)]
    [InlineData("PUT", $"{DeletedUserUri}/disabled")]
    [InlineData("DELETE", $"{DeletedUserUri}/disabled")]
    [InlineData("GET", $"{DeletedUserUri}/access")]
    [InlineData("POST", $"{DeletedUserUri}/access/changes")]
    [InlineData("PUT", $"{DeletedUserUri}/permissions/{Permissions.Users.Read}")]
    [InlineData("DELETE", $"{DeletedUserUri}/permissions/{Permissions.Users.Read}")]
    [InlineData("PUT", $"{DeletedUserUri}/roles/00000009-0000-8000-8000-000000000001")]
    [InlineData("DELETE", $"{DeletedUserUri}/roles/00000009-0000-8000-8000-000000000001")]
    [InlineData("PUT", DeletedPersonUri)]
    [InlineData("PUT", $"{DeletedPersonUri}/contact-details")]
    [InlineData("DELETE", DeletedPersonUri)]
    public async Task Change_DeletedItem_Status404(string method, string requestUri)
    {
        // an id that doesn't exist is a 404 as well, so make sure that these do
        foreach (var uri in new[] { DeletedPersonUri, DeletedUserUri })
        {
            var get = new FluentHttpRequest(HttpMethod.Get, $"{uri}?Deleted=only").SetAuthorizationHeader("Bearer", TestTokens.Create(subject: TestTokens.SubjectActiveUser));
            (await HttpClient.SendAsyncAndReadResponseAsString(request: get, output: Output)).StatusCode.Should().Be(HttpStatusCode.OK, because: uri);
        }

        foreach (var query in new[] { "", "?Deleted=include" })
        {
            var request = new FluentHttpRequest(new HttpMethod(method), requestUri + query).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: TestTokens.SubjectActiveUser)).AddHeader(Headers.Keys.IfMatch, $"\"{Guid.Empty}\"");
            request = (method, requestUri) switch
            {
                ("PUT", DeletedUserUri) => request.SetJsonContent(new UpdateUser { Username = "changed-after-deletion" }),
                ("POST", $"{DeletedUserUri}/access/changes") => request.SetJsonContent(new ChangeUserAccess()),
                ("PUT", DeletedPersonUri) => request.SetJsonContent(new UpdatePerson { DisplayName = "Changed After Deletion" }),
                ("PUT", $"{DeletedPersonUri}/contact-details") => request.SetJsonContent(new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [] }),
                _ => request,
            };
            (await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output)).StatusCode.Should().Be(HttpStatusCode.NotFound, because: query);
        }
    }

    [Fact]
    public async Task Change_DeletedRole_Status404()
    {
        // arrange: the seeded data has no deleted role
        var created = await Send(new FluentHttpRequest(HttpMethod.Post, "/v1/roles").SetJsonContent(new { name = "change-deleted" }));
        var uri = $"/v1/roles/{created.Message.Headers.GetValues("Entity-Id").Single()}";
        (await Send(new FluentHttpRequest(HttpMethod.Delete, uri))).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // act and assert
        foreach (var query in new[] { "", "?Deleted=include" })
        {
            var update = new FluentHttpRequest(HttpMethod.Put, uri + query).SetJsonContent(new UpdateRole { Name = "changed-after-deletion" }).AddHeader(Headers.Keys.IfMatch, created.Message.Headers.ETag!.ToString());
            (await Send(update)).StatusCode.Should().Be(HttpStatusCode.NotFound, because: query);
            var changes = new FluentHttpRequest(HttpMethod.Post, $"{uri}/permissions/changes{query}").SetJsonContent(new ChangeRolePermissions { AddPermissions = [Permissions.Users.Read] }).AddHeader(Headers.Keys.IfMatch, created.Message.Headers.ETag.ToString());
            (await Send(changes)).StatusCode.Should().Be(HttpStatusCode.NotFound, because: query);
        }
        foreach (var (method, requestUri) in new[] { (HttpMethod.Delete, uri), (HttpMethod.Put, $"{uri}/permissions/{Permissions.Users.Read}"), (HttpMethod.Delete, $"{uri}/permissions/{Permissions.Users.Read}"), (HttpMethod.Put, uri.Replace("/v1/", "/v1/users/00000005-000f-8000-8000-000000000001/", StringComparison.Ordinal)) })
        {
            foreach (var query in new[] { "", "?Deleted=include" })
                (await Send(new FluentHttpRequest(method, requestUri + query))).StatusCode.Should().Be(HttpStatusCode.NotFound, because: $"{method} {requestUri}{query}");
        }

        Task<StringHttpResponse> Send(FluentHttpRequest request) => HttpClient.SendAsyncAndReadResponseAsString(request: request.SetAuthorizationHeader("Bearer", TestTokens.Create(subject: TestTokens.SubjectActiveUser)), output: Output);
    }

    // soft deleted records must never grant anything
    [Theory]
    [InlineData(nameof(UserPermission))]
    [InlineData(nameof(RolePermission))]
    [InlineData(nameof(UserRole))]
    [InlineData(nameof(Role))] // the records linking it to the user and its permissions remain
    public async Task Request_GrantSoftDeleted_Status403(string deleted)
    {
        // arrange
        var subject = $"deleted-{deleted}";
        var user = await Register(subject);
        List<SoftDeletableEntity> grants = [];
        await Save(dbContext =>
        {
            if (deleted == nameof(UserPermission))
            {
                grants.Add(NewUserPermission(dbContext, user.Id, Permissions.Countries.Read));
            }
            else
            {
                var role = new Role { Id = dbContext.CreateSequentialGuid(), Name = subject };
                grants.Add(role);
                grants.Add(new RolePermission { Id = dbContext.CreateSequentialGuid(), RoleId = role.Id, Permission = Permissions.Countries.Read });
                grants.Add(new UserRole { Id = dbContext.CreateSequentialGuid(), RoleId = role.Id, UserId = user.Id });
            }
            dbContext.AddRange(grants);
        });
        (await GetCountries(subject)).Should().Be(HttpStatusCode.OK);

        // act
        await Save(dbContext =>
        {
            var grant = grants.Single(x => x.GetType().Name == deleted);
            dbContext.Attach(grant);
            grant.SetDeletedAndModifiedBy(SystemLabels.System, on: DateTime.UtcNow);
            if (grant is not RolePermission) return;
            var role = grants.OfType<Role>().Single();
            dbContext.Attach(role);
            role.Version = Guid.NewGuid(); // covers its permissions, so it has to change with them
        });

        // assert
        (await GetCountries(subject)).Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetMe_NewlyRegisteredUser_Status200WithoutPermissions()
    {
        await Register("me-new");
        (await GetMe("me-new")).Permissions.Should().BeEmpty();
    }

    // open to every registered user, for their own details; nothing else of /v1/people is
    [Theory]
    [InlineData("/v1/me/access")]
    [InlineData("/v1/me/person")]
    [InlineData("/v1/me/username-suggestion")] // also open to someone who isn't registered, see MeControllerTests
    [InlineData("/v1/cldr-locales")]
    [InlineData("/v1/iana-time-zones")]
    [InlineData("/v1/system-status")]
    public async Task Get_NewlyRegisteredUser_Status200WithoutPermissions(string requestUri)
    {
        // arrange
        var subject = $"new-{Guid.CreateVersion7()}";
        await Register(subject);
        var request = new FluentHttpRequest(HttpMethod.Get, requestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetMe(subject)).Permissions.Should().BeEmpty();
    }

    // the same for changing how they see the frontend
    [Theory]
    [InlineData("PUT", "/v1/me/preferences/appearance")]
    [InlineData("PUT", "/v1/me/preferences/lists/people")]
    [InlineData("DELETE", "/v1/me/preferences")]
    public async Task ChangePreferences_NewlyRegisteredUser_Status204WithoutPermissions(string method, string requestUri)
    {
        // arrange
        var subject = $"new-{Guid.CreateVersion7()}";
        await Register(subject);
        var request = new FluentHttpRequest(new HttpMethod(method), requestUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        if (requestUri.EndsWith("/appearance", StringComparison.Ordinal)) request.SetJsonContent(new UpdateUserAppearance { MainColor = MainColor.Teal, Theme = Theme.Dark });
        else if (method == "PUT") request.SetJsonContent(new UpdateUserListPreference { AddedColumns = [], HiddenColumns = [] });

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await GetMe(subject)).Permissions.Should().BeEmpty();
    }

    [Fact]
    public async Task GetMe_Administrator_Status200WithAllPermissions() => (await GetMe(TestTokens.SubjectActiveUser)).Permissions.Should().BeEquivalentTo(Permissions.All);

    private async Task<CurrentUserModel> GetMe(string subject)
    {
        var request = new FluentHttpRequest(HttpMethod.Get, "/v1/me").SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<CurrentUserModel>(request: request, output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return response.Content!;
    }

    private async Task<HttpStatusCode> GetCountries(string subject)
    {
        var request = new FluentHttpRequest(HttpMethod.Get, CountriesUri).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        return (await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output)).StatusCode;
    }

    private async Task<UserModel> Register(string subject)
    {
        var request = new FluentHttpRequest(HttpMethod.Post, "/v1/me").SetJsonContent(new RegisterUser { Username = subject }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<UserModel>(request: request, output: Output);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return response.Content!;
    }

    private async Task Save(Action<ApplicationDbContext> change)
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        change(dbContext);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static UserPermission NewUserPermission(ApplicationDbContext dbContext, Guid userId, string permission) => new() { Id = dbContext.CreateSequentialGuid(), UserId = userId, Permission = permission };
}
