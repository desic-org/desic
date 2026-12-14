using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.People.Create;
using Desic.Application.People.Update;
using Desic.Application.People.UpdateContactDetails;
using Desic.Application.Roles.Create;
using Desic.Application.Users;
using Desic.Application.Users.Create;
using Desic.Application.Users.Current;
using Desic.Application.Users.Register;
using Desic.Application.Users.Update;
using Desic.Domain.Authorization;
using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Extensions;
using Desic.Domain.Labels;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Desic.Domain.UserPermissions;
using Desic.Domain.UserRoles;
using Desic.Infrastructure.Data;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace Desic.Api.Tests.Functional;

public class PermissionTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output, authenticated: false), IClassFixture<SeededAppDatabase>
{
    private const string AdministratorRoleUri = "/v1/roles/00000009-0000-0000-0000-000000000001";
    private const string CountriesUri = "/v1/iso3166-countries";
    private const string UnknownUserUri = "/v1/users/a0000000-0000-0000-0000-000000000001";
    private const string UnknownPersonUri = "/v1/people/a0000000-0000-0000-0000-000000000002";

    [Theory]
    [InlineData("GET", CountriesUri, Permissions.Countries.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/entity-types", Permissions.EntityTypes.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/people", Permissions.People.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/people/00000013-000f-0000-0000-000000000001", Permissions.People.Read, HttpStatusCode.OK)]
    [InlineData("POST", "/v1/people", Permissions.People.Create, HttpStatusCode.Created)]
    [InlineData("PUT", UnknownPersonUri, Permissions.People.Update, HttpStatusCode.NotFound)] // not found: allowed, but there is no such person
    [InlineData("PUT", $"{UnknownPersonUri}/contact-details", Permissions.People.Update, HttpStatusCode.NotFound)] // both permissions are needed
    [InlineData("PUT", $"{UnknownPersonUri}/contact-details", Permissions.People.ReadContactDetails, HttpStatusCode.NotFound)]
    [InlineData("DELETE", UnknownPersonUri, Permissions.People.Delete, HttpStatusCode.NotFound)]
    [InlineData("GET", "/v1/users", Permissions.Users.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/users/00000005-000f-0000-0000-000000000001", Permissions.Users.Read, HttpStatusCode.OK)]
    [InlineData("POST", "/v1/users", Permissions.Users.Create, HttpStatusCode.Created)]
    [InlineData("PUT", UnknownUserUri, Permissions.Users.Update, HttpStatusCode.NotFound)] // not found: allowed, but there is no such user
    [InlineData("DELETE", UnknownUserUri, Permissions.Users.Delete, HttpStatusCode.NotFound)]
    [InlineData("PUT", $"{UnknownUserUri}/disabled", Permissions.Users.Disable, HttpStatusCode.NotFound)]
    [InlineData("DELETE", $"{UnknownUserUri}/disabled", Permissions.Users.Disable, HttpStatusCode.NotFound)]
    [InlineData("GET", $"{UnknownUserUri}/access", Permissions.Users.ManageAccess, HttpStatusCode.NotFound)]
    [InlineData("PUT", $"{UnknownUserUri}/permissions/{Permissions.Users.Read}", Permissions.Users.ManageAccess, HttpStatusCode.NotFound)]
    [InlineData("DELETE", $"{UnknownUserUri}/permissions/{Permissions.Users.Read}", Permissions.Users.ManageAccess, HttpStatusCode.NotFound)]
    [InlineData("PUT", $"{UnknownUserUri}/roles/00000009-0000-0000-0000-000000000001", Permissions.Users.ManageAccess, HttpStatusCode.NotFound)]
    [InlineData("DELETE", $"{UnknownUserUri}/roles/00000009-0000-0000-0000-000000000001", Permissions.Users.ManageAccess, HttpStatusCode.NotFound)]
    [InlineData("GET", "/v1/permissions", Permissions.Roles.Read, HttpStatusCode.OK)]
    [InlineData("GET", "/v1/roles", Permissions.Roles.Read, HttpStatusCode.OK)]
    [InlineData("GET", AdministratorRoleUri, Permissions.Roles.Read, HttpStatusCode.OK)]
    [InlineData("POST", "/v1/roles", Permissions.Roles.Manage, HttpStatusCode.Created)]
    [InlineData("DELETE", AdministratorRoleUri, Permissions.Roles.Manage, HttpStatusCode.Conflict)] // conflict: allowed, but this role can't be changed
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
                ("POST", "/v1/people") => request.SetJsonContent(new CreatePerson { DisplayName = "Created With Permission" }),
                ("PUT", UnknownPersonUri) => request.SetJsonContent(new UpdatePerson { DisplayName = "Updated With Permission" }).AddHeader(Headers.Keys.IfMatch, $"\"{Guid.Empty}\""),
                ("PUT", $"{UnknownPersonUri}/contact-details") => request.SetJsonContent(new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [] }).AddHeader(Headers.Keys.IfMatch, $"\"{Guid.Empty}\""),
                ("POST", "/v1/users") => request.SetJsonContent(new CreateUser { Username = "created-with-permission" }),
                ("PUT", UnknownUserUri) => request.SetJsonContent(new UpdateUser { Username = "updated-with-permission" }).AddHeader(Headers.Keys.IfMatch, $"\"{Guid.Empty}\""),
                _ => request,
            };
        }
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
    [InlineData("/v1/me/person")]
    [InlineData("/v1/cldr-locales")]
    [InlineData("/v1/iana-time-zones")]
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
