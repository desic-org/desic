using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Api.Tests.Functional.TestSupport;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Roles.Create;
using Desic.Application.Roles.Update;
using Desic.Application.SystemStatuses;
using Desic.Application.SystemStatuses.Update;
using Desic.Application.Users.Access.Change;
using Desic.Application.Users.Preferences;
using Desic.Application.Users.Register;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Domain.SystemStatuses;
using Desic.Domain.UserAppearances;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Hosting;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Http.Headers;

namespace Desic.Api.Tests.Functional;

public class SystemModeTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    private const string Message = "Back at 14:00";
    private const string StatusUri = "/v1/system-status";
    private readonly SeededAppDatabase _testDatabase = testDatabase;

    [Fact]
    public async Task Change_WhileReadOnly_Status403WithTypeAndMessageAndNothingSaved()
    {
        // arrange
        const string roleName = "refused";
        await SetMode(SystemMode.ReadOnly);

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: new FluentHttpRequest(HttpMethod.Post, "/v1/roles").SetJsonContent(new CreateRole { Name = roleName }), output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content.Should().BeEquivalentTo(new { Status = 403, Type = "urn:problem-type:read-only", Title = "The system is read-only, so nothing can be changed at the moment.", Detail = Message });
        (await Query(x => x.Roles.WhereNotDeleted().AnyAsync(r => r.Name == roleName, TestContext.Current.CancellationToken))).Should().BeFalse();
        Services.GetFakeLogCollector().GetSnapshot().Should().ContainSingle(x => x.Id.Id == LogEvents.RequestRefusedByMode)
            .Which.Message.Should().Be("Request POST /v1/roles refused, because the mode of the system is ReadOnly");
        Services.GetFakeLogCollector().GetSnapshot().Should().NotContain(x => x.Level >= LogLevel.Error); // also not of EF Core, since the mode is known before the transaction starts
    }

    [Fact]
    public async Task ChangeSeveralAtOnce_WhileReadOnly_Status403AndNothingSaved()
    {
        // arrange
        await SetMode(SystemMode.ReadOnly); // the ETag is still there, so that is not why it is refused
        var accessUri = $"/v1/users/{TestUsers.User04Active.Id}/access";
        var get = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, accessUri), output: Output);
        var request = new FluentHttpRequest(HttpMethod.Post, $"{accessUri}/changes").AddHeader(Headers.Keys.IfMatch, get.Message.Headers.ETag!.ToString())
            .SetJsonContent(new ChangeUserAccess { AddRoleIds = [SystemRoles.Administrator.Id], AddPermissions = [Permissions.Users.Read, Permissions.Users.Create] });

        // act
        var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: request, output: Output);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Content!.Type.Should().Be(ProblemTypes.ReadOnly);
        (await Query(x => x.UserRoles.WhereNotDeleted().AnyAsync(r => r.UserId == TestUsers.User04Active.Id, TestContext.Current.CancellationToken))).Should().BeFalse();
        (await Query(x => x.UserPermissions.WhereNotDeleted().AnyAsync(p => p.UserId == TestUsers.User04Active.Id, TestContext.Current.CancellationToken))).Should().BeFalse();
    }

    [Fact]
    public async Task ChangeOfPreferencesAndReading_WhileReadOnly_Succeed()
    {
        // arrange
        await SetMode(SystemMode.ReadOnly);

        // act
        var appearance = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Put, "/v1/me/preferences/appearance").SetJsonContent(new UserAppearanceModel { MainColor = MainColor.Teal, Theme = Theme.Dark }), output: Output);
        var people = await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, "/v1/people"), output: Output);

        // assert
        appearance.StatusCode.Should().Be(HttpStatusCode.NoContent);
        people.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Change_SeveralAtTheSameMoment_AllSucceed() // with sqlite many were a 500 ("database is locked") when a save had no transaction from its start
    {
        // arrange
        await SetMode(SystemMode.Normal); // the database is shared by the tests of this class
        var roles = new List<(Guid Id, string? Version)>();
        for (var i = 0; i < 6; i++)
        {
            using var response = await HttpClient.SendAsync(new FluentHttpRequest(HttpMethod.Post, "/v1/roles").SetJsonContent(new CreateRole { Name = $"same-moment-{i}" }).HttpRequestMessage, TestContext.Current.CancellationToken);
            roles.Add((Guid.Parse(response.Headers.GetValues(Headers.Keys.EntityId).Single()), response.Headers.ETag?.ToString()));
        }

        for (var round = 0; round < 20; round++)
        {
            // act
            var responses = await Task.WhenAll(roles.Select((role, i) => HttpClient.SendAsync(new FluentHttpRequest(HttpMethod.Put, $"/v1/roles/{role.Id}")
                .SetJsonContent(new UpdateRole { Name = $"same-moment-{i}-{round}" }).AddHeader(Headers.Keys.IfMatch, role.Version).HttpRequestMessage, TestContext.Current.CancellationToken)));

            // assert
            responses.Should().AllSatisfy(x => x.StatusCode.Should().Be(HttpStatusCode.OK));
            roles = [.. roles.Zip(responses, (role, response) => (role.Id, response.Headers.ETag?.ToString()))];
        }
    }

    // found by going through all endpoints, so a new one is included by itself
    [Fact]
    public async Task Request_EveryEndpointWhileDown_Status503ExceptTheStatusAndTheAnonymousOnes()
    {
        // arrange
        await SetMode(SystemMode.Down);
        var endpoints = Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().Where(x => x.Metadata.GetMetadata<IAllowAnonymous>() == null)
            .SelectMany(x => x.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods, (x, method) => (Method: method, Uri: GetUri(x.RoutePattern)))
            .ToList();
        endpoints.Should().HaveCountGreaterThan(35).And.Contain([("POST", "/v1/me"), ("PUT", "/v1/me/preferences/appearance"), ("DELETE", "/v1/users/x/roles/x")]);

        // act
        var allowed = new List<(string Method, string Uri)>();
        foreach (var (method, uri) in endpoints)
        {
            var response = await HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: new FluentHttpRequest(new HttpMethod(method), uri), output: Output);
            if (response.StatusCode != HttpStatusCode.ServiceUnavailable)
            {
                allowed.Add((method, uri));
                continue;
            }
            response.Content.Should().BeEquivalentTo(new { Status = 503, Type = "urn:problem-type:down", Title = "The system is down for maintenance.", Detail = Message }, because: $"{method} {uri}");
            response.Message.Headers.GetValues(Headers.Keys.SystemMode).Should().Equal("Down");
            response.Message.Headers.RetryAfter.Should().BeNull();
        }

        // assert
        allowed.Should().BeEquivalentTo([("GET", StatusUri), ("PUT", StatusUri)]);
        (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, "/v1/unknown"), output: Output)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await HttpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, "/v1/healthz/ready"), output: Output)).StatusCode.Should().Be(HttpStatusCode.OK);
        Services.GetFakeLogCollector().GetSnapshot().Should().NotContain(x => x.Level >= LogLevel.Error);

        static string GetUri(RoutePattern pattern) => "/" + string.Join('/', pattern.PathSegments.Select(x => x.Parts.Single() is RoutePatternLiteralPart literal ? literal.Content : "x"));
    }

    // the answers of an api that is down or read-only don't depend on who asks, but someone without a login learns nothing
    [Theory]
    [InlineData(SystemMode.Normal)]
    [InlineData(SystemMode.ReadOnly)]
    [InlineData(SystemMode.Down)]
    public async Task Request_AnyAnswer_HasTheModeOnlyWithALogin(SystemMode mode)
    {
        // arrange
        await SetMode(mode);
        var notRegistered = $"Bearer {TestTokens.Create(subject: "never-registered")}";

        // act and assert
        foreach (var (method, uri, authorization, expected) in new (HttpMethod, string, string?, HttpStatusCode)[]
        {
            (HttpMethod.Get, "/v1/people", null, HttpStatusCode.OK),
            (HttpMethod.Get, "/v1/people?count=-1", null, HttpStatusCode.BadRequest),
            (HttpMethod.Get, "/v1/people/a0000000-0000-0000-0000-000000000001", null, HttpStatusCode.NotFound),
            (HttpMethod.Get, "/v1/unknown", null, HttpStatusCode.NotFound),
            (HttpMethod.Get, "/v1/people", notRegistered, HttpStatusCode.Forbidden),
        })
        {
            var response = await Send(method, uri, authorization);
            response.StatusCode.Should().Be(mode == SystemMode.Down ? HttpStatusCode.ServiceUnavailable : expected, because: uri);
            response.Message.Headers.GetValues(Headers.Keys.SystemMode).Should().Equal([mode.ToString()], because: uri);
            if (mode == SystemMode.Down) response.Content.Should().Contain(Message);
        }
        foreach (var (uri, authorization, expected) in new[] { ("/v1/people", "Bearer not-a-token", HttpStatusCode.Unauthorized), (StatusUri, "Bearer not-a-token", HttpStatusCode.Unauthorized), ("/v1/healthz/live", null, HttpStatusCode.OK) })
        {
            var response = await Send(HttpMethod.Get, uri, authorization);
            response.StatusCode.Should().Be(expected, because: uri);
            response.Message.Headers.Contains(Headers.Keys.SystemMode).Should().BeFalse(because: uri);
            response.Content.Should().NotContain(Message).And.NotContain("urn:problem-type:down");
        }

        async Task<(HttpStatusCode StatusCode, string Content, HttpResponseMessage Message)> Send(HttpMethod method, string uri, string? authorization)
        {
            var request = new FluentHttpRequest(method, uri);
            if (authorization != null) request.SetAuthorizationHeader(AuthenticationHeaderValue.Parse(authorization));
            var message = await HttpClient.SendAsync(request.HttpRequestMessage, TestContext.Current.CancellationToken);
            return (message.StatusCode, await message.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), message);
        }
    }

    [Theory]
    [InlineData(SystemMode.ReadOnly)]
    [InlineData(SystemMode.Down)]
    public async Task Update_WhileClientsKeepSaving_NothingSavedOnceItHasSucceeded(SystemMode mode)
    {
        // arrange
        await SetMode(SystemMode.Normal);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var prefix = $"keep-saving-{mode}-";
        var saved = 0;
        var clients = Enumerable.Range(0, 6).Select(client => Task.Run(async () =>
        {
            var statusCodes = new List<HttpStatusCode>();
            while (!stop.IsCancellationRequested)
            {
                using var response = await HttpClient.SendAsync(new FluentHttpRequest(HttpMethod.Post, "/v1/roles").SetJsonContent(new CreateRole { Name = $"{prefix}{client}-{statusCodes.Count}" }).HttpRequestMessage, TestContext.Current.CancellationToken);
                statusCodes.Add(response.StatusCode);
                if (response.StatusCode == HttpStatusCode.Created) Interlocked.Increment(ref saved);
            }
            return statusCodes;
        }, TestContext.Current.CancellationToken)).ToList();
        while (Volatile.Read(ref saved) < 20) await Task.Delay(10, TestContext.Current.CancellationToken);

        // act
        (await UpdateStatus(mode)).StatusCode.Should().Be(HttpStatusCode.OK);
        var afterSwitch = await CountRoles();
        await Task.Delay(500, TestContext.Current.CancellationToken); // they keep trying
        await stop.CancelAsync();
        var statusCodes = (await Task.WhenAll(clients)).SelectMany(x => x).ToList();

        // assert
        (await CountRoles()).Should().Be(afterSwitch).And.Be(saved);
        var refused = mode == SystemMode.Down ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.Forbidden;
        statusCodes.Distinct().Should().BeEquivalentTo([HttpStatusCode.Created, refused]);
        (await UpdateStatus(SystemMode.Normal)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await CreateRole($"{prefix}after")).StatusCode.Should().Be(HttpStatusCode.Created);

        Task<int> CountRoles() => Query(x => x.Roles.WhereNotDeleted().CountAsync(r => r.Name.StartsWith(prefix), TestContext.Current.CancellationToken));
    }

    // the mode can change between the start of a request and the moment that it saves
    [Fact]
    public async Task Change_ReadOnlySinceTheRequestStarted_RefusedWithTheNewModeInTheHeader()
    {
        // arrange: the request reads the mode, and then waits for this transaction: with sql server when it looks up the user, with sqlite when it saves
        await SetMode(SystemMode.Normal);
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        // to another value: sql server usually doesn't let a reader wait for an update that changes nothing
        await context.Users.WhereNotDeleted().Where(x => x.Id == TestUsers.User01Active.Id).ExecuteUpdateAsync(x => x.SetProperty(u => u.ModifiedOn, DateTime.UtcNow), TestContext.Current.CancellationToken);

        // act
        var change = CreateRole("refused-since");
        await Task.Delay(500, TestContext.Current.CancellationToken);
        change.IsCompleted.Should().BeFalse();
        var status = await context.SystemStatuses.AsTracking().SingleAsync(TestContext.Current.CancellationToken);
        status.Mode = SystemMode.ReadOnly;
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        await transaction.CommitAsync(TestContext.Current.CancellationToken);
        var response = await change;

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.Headers.GetValues(Headers.Keys.SystemMode).Should().Equal("ReadOnly");
        (await Query(x => x.Roles.WhereNotDeleted().AnyAsync(r => r.Name == "refused-since", TestContext.Current.CancellationToken))).Should().BeFalse();
    }

    [Fact]
    public async Task Register_WhileReadOnly_RefusedAndPossibleAfterwards()
    {
        // arrange
        const string subject = "register-while-read-only";
        await SetMode(SystemMode.ReadOnly);

        // act
        var refused = await Register();
        await SetMode(SystemMode.Normal);
        var afterwards = await Register();

        // assert
        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        refused.Content.Should().BeEquivalentTo(new { Type = "urn:problem-type:read-only", Detail = Message });
        afterwards.StatusCode.Should().Be(HttpStatusCode.Created);

        Task<ObjectHttpResponse<ProblemDetails>> Register()
        {
            var request = new FluentHttpRequest(HttpMethod.Post, "/v1/me").SetJsonContent(new RegisterUser { Username = subject }).SetAuthorizationHeader("Bearer", TestTokens.Create(subject: subject));
            return HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: request, output: Output);
        }
    }

    // any request can save these, also the ones that are possible in this mode
    [Theory]
    [InlineData(SystemMode.ReadOnly)]
    [InlineData(SystemMode.Down)]
    public async Task Get_NewDetailsOfTheLogin_SkippedQuietlyAndSavedByTheFirstRequestWhenNormal(SystemMode mode)
    {
        // arrange
        await SetMode(SystemMode.Normal);
        var subject = $"new-details-{mode}";
        await Send(HttpMethod.Post, "/v1/me", "Old Name", minutesAgo: 10, new RegisterUser { Username = subject });
        await SetMode(mode);

        // act
        var status = await Send(HttpMethod.Get, StatusUri, "New Name", minutesAgo: 5);
        var whileNotNormal = await GetName();
        await SetMode(SystemMode.Normal);
        await Send(HttpMethod.Get, "/v1/me", "New Name", minutesAgo: 5);

        // assert
        status.Should().Be(HttpStatusCode.OK);
        whileNotNormal.Should().Be("Old Name");
        (await GetName()).Should().Be("New Name");
        Services.GetFakeLogCollector().GetSnapshot().Should().NotContain(x => x.Level >= LogLevel.Error);

        Task<string?> GetName() => Query(x => x.Users.WhereNotDeleted().Where(u => u.Username == subject).Join(x.People.WhereNotDeleted(), u => u.PersonId, p => p.Id, (_, p) => p.DisplayName).SingleAsync(TestContext.Current.CancellationToken));

        async Task<HttpStatusCode> Send(HttpMethod method, string uri, string name, int minutesAgo, RegisterUser? body = null)
        {
            var token = TestTokens.Create(subject: subject, claims: new Dictionary<string, object> { ["name"] = name }, issuedAt: DateTime.UtcNow.AddMinutes(-minutesAgo));
            var request = new FluentHttpRequest(method, uri).SetAuthorizationHeader("Bearer", token);
            if (body != null) request.SetJsonContent(body);
            return (await HttpClient.SendAsyncAndReadResponseAsString(request: request, output: Output)).StatusCode;
        }
    }

    // the setting can only make it stricter, and says so in minimumMode
    [Theory]
    [InlineData(SystemMode.Normal, SystemMode.ReadOnly, SystemMode.ReadOnly)]
    [InlineData(SystemMode.ReadOnly, SystemMode.ReadOnly, SystemMode.ReadOnly)]
    [InlineData(SystemMode.Down, SystemMode.ReadOnly, SystemMode.Down)]
    [InlineData(SystemMode.Normal, SystemMode.Down, SystemMode.Down)]
    [InlineData(SystemMode.ReadOnly, SystemMode.Down, SystemMode.Down)]
    [InlineData(SystemMode.Down, SystemMode.Normal, SystemMode.Down)]
    public async Task Request_ModeInTheConfiguration_StrictestOneCounts(SystemMode chosen, SystemMode configured, SystemMode expected)
    {
        // arrange
        await using var baseFactory = new TestWebApplicationFactory<Program>(_testDatabase.GetConnectionString(), _testDatabase.DbProvider);
        await using var factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("SystemStatus:Mode", configured.ToString());
            builder.UseSetting("SystemStatus:Message", "of the configuration");
        });
        using var httpClient = factory.CreateDefaultClient(baseAddress: new Uri("https://localhost"), handlers: new OpenApiContractHandler(GetOpenApiDocument));

        // act
        var updated = await httpClient.SendAsyncAndReadResponseAsJson<SystemStatusModel>(request: new FluentHttpRequest(HttpMethod.Put, StatusUri).SetJsonContent(new { mode = chosen, message = "of the record" }), output: Output);
        var read = await httpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Get, "/v1/people"), output: Output);
        var change = await httpClient.SendAsyncAndReadResponseAsString(request: new FluentHttpRequest(HttpMethod.Post, "/v1/roles").SetJsonContent(new CreateRole { Name = $"configuration-{chosen}-{configured}" }), output: Output);
        await SetMode(SystemMode.Normal);

        // assert
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        updated.Content.Should().BeEquivalentTo(new { Mode = expected, MinimumMode = configured });
        updated.Message.Headers.GetValues(Headers.Keys.SystemMode).Should().Equal(expected.ToString());
        read.StatusCode.Should().Be(expected == SystemMode.Down ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK);
        change.StatusCode.Should().Be(expected == SystemMode.Down ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.Forbidden);
    }

    private async Task<HttpResponseMessage> CreateRole(string name)
        => await HttpClient.SendAsync(new FluentHttpRequest(HttpMethod.Post, "/v1/roles").SetJsonContent(new CreateRole { Name = name }).HttpRequestMessage, TestContext.Current.CancellationToken);

    private async Task<HttpResponseMessage> UpdateStatus(SystemMode mode)
        => await HttpClient.SendAsync(new FluentHttpRequest(HttpMethod.Put, StatusUri).SetJsonContent(new UpdateSystemStatus { Mode = mode }).HttpRequestMessage, TestContext.Current.CancellationToken);

    private async Task SetMode(SystemMode mode, string? message = Message)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.SystemStatuses.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        context.SystemStatuses.Add(new SystemStatus { Id = SystemStatus.SingleId, Mode = mode, Message = message });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<T> Query<T>(Func<ApplicationDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }
}
