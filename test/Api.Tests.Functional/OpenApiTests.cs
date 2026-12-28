using AwesomeAssertions;
using Desic.Api.Tests.Functional.TestSupport;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;
using Desic.Domain.Roles;
using Desic.Domain.SystemStatuses;
using Desic.Domain.Users;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.OpenApi;
using System.Net;

namespace Desic.Api.Tests.Functional;

// uses the api's own startup without a database (none of these requests need one)
public sealed class OpenApiTests : IDisposable
{
    private const string DocumentUri = "/openapi/v1.json";
    private const string SwaggerUiUri = "/swagger/index.html";
    private const string FrontendDocumentPath = "src/web/openapi.json";

    private readonly WebApplicationFactory<Program> _factory = new();

    [Fact]
    public async Task Document_Development_ValidAndDescribesApi()
    {
        // arrange
        using var httpClient = CreateClient("Development");

        // act
        var json = await httpClient.GetStringAsync(DocumentUri, TestContext.Current.CancellationToken);

        // assert
        var (document, diagnostic) = OpenApiDocument.Parse(json, OpenApiConstants.Json);
        diagnostic!.Errors.Should().BeEmpty();
        document.Should().NotBeNull();
        document.Paths.Keys.Should().Contain(["/v1/entity-types", "/v1/iso3166-countries", "/v1/me", "/v1/me/person", "/v1/me/person/contact-details", "/v1/people", "/v1/people/{id}", "/v1/people/{id}/contact-details", "/v1/system-status", "/v1/users", "/v1/users/{id}"]);
        document.Paths.Keys.Should().AllSatisfy(x => x.Split('/').Where(segment => !segment.StartsWith('{')).Should().AllSatisfy(segment => segment.Should().MatchRegex("^[a-z0-9-]*$"))); // lowercase kebab-case
        document.Paths.Values.SelectMany(x => x.Operations!.Values).Select(x => x.OperationId).Should().NotContainNulls().And.OnlyHaveUniqueItems().And.Contain("Users_Get");
        // the transformers are registered (see their unit tests for details)
        document.Components!.SecuritySchemes.Should().ContainKey("Bearer");
        document.Components.Schemas.Should().ContainKey("User").And.NotContainKey("UserModel");
        document.Paths["/v1/users"].Operations![HttpMethod.Post].Responses!.Keys.Should().Equal("201", "400", "401", "403", "409", "413", "415", "503");
        document.Components.Schemas["User"].Required.Should().BeEquivalentTo("id", "isActive", "personId", "username", "created", "modified"); // deleted is only there when a record is deleted
        document.Components.Schemas["Person"].Required.Should().Contain(["id", "displayNameSource", "givenNameSource", "familyNameSource", "localeSource", "timeZoneSource"]).And.NotContain(["emailAddresses", "phoneNumbers", "userId", "displayName"]); // the lists are left out for callers who may not see them
        document.Components.Schemas["ListRolesResult"].Properties!["startIndex"].Type.Should().Be(JsonSchemaType.Integer); // not also a string
        document.Paths["/v1/users"].Operations![HttpMethod.Post].Responses!["201"].Headers.Should().ContainKeys("Location", "Entity-Id", "ETag");
        foreach (var path in new[] { "/v1/people", "/v1/people/{id}", "/v1/roles", "/v1/roles/{id}", "/v1/users", "/v1/users/{id}" })
        {
            var deleted = document.Paths[path].Operations![HttpMethod.Get].Parameters!.Single(x => x.Name == "Deleted");
            deleted.Required.Should().BeFalse(because: path);
            deleted.Schema!.Default!.GetValue<string>().Should().Be("Exclude", because: path);
        }
        var update = document.Paths["/v1/users/{id}"].Operations![HttpMethod.Put];
        update.Responses!.Keys.Should().Equal("200", "400", "401", "403", "404", "409", "412", "413", "415", "428", "503");
        update.Responses["200"].Headers.Should().ContainKey("ETag");
        update.Parameters.Should().ContainSingle(x => x.Name == "If-Match").Which.Required.Should().BeTrue();
    }

    [Fact]
    public async Task Document_Development_ErrorResponsesAreProblemDetails()
    {
        // arrange
        using var httpClient = CreateClient("Development");

        // act
        var json = await httpClient.GetStringAsync(DocumentUri, TestContext.Current.CancellationToken);

        // assert
        var (document, _) = OpenApiDocument.Parse(json, OpenApiConstants.Json);
        var operations = document!.Paths.SelectMany(x => x.Value.Operations!.Values).ToList();
        var errorResponses = operations.SelectMany(x => x.Responses!).Where(x => x.Key.StartsWith('4') || x.Key == "503").ToList();
        errorResponses.Should().NotBeEmpty().And.AllSatisfy(x =>
        {
            x.Value.Content.Should().ContainSingle().Which.Key.Should().Be("application/problem+json");
            var schema = x.Value.Content.Single().Value.Schema.Should().BeOfType<OpenApiSchemaReference>().Subject;
            schema.Reference.Id.Should().Be(x.Key == "400" ? "ValidationProblemDetails" : "ProblemDetails");
        });
        operations.SelectMany(x => x.Responses!).Where(x => x.Key == "401").Should().AllSatisfy(x => x.Value.Headers!["WWW-Authenticate"].Required.Should().BeTrue());
        document.Paths["/v1/users"].Operations![HttpMethod.Post].Responses!["413"].Description.Should().Be("The request body is larger than 100 KB."); // the text that all actions share
        document.Components!.Schemas!["ProblemDetails"].Properties.Should().ContainKeys("status", "traceId").And.NotContainKey("errors");
        document.Components.Schemas["ValidationProblemDetails"].Properties.Should().ContainKeys("status", "traceId", "errors");
        // returned by the framework, so not declared by the actions
        document.Paths["/v1/users/{id}"].Operations![HttpMethod.Get].Responses!.Keys.Should().Equal("200", "400", "401", "403", "404", "503"); // id is not a guid
        document.Paths["/v1/me"].Operations![HttpMethod.Get].Responses!.Keys.Should().Equal("200", "401", "403", "404", "503"); // no input
        document.Paths["/v1/system-status"].Operations![HttpMethod.Get].Responses!.Keys.Should().Equal("200", "401", "403"); // also works while the system is down
        document.Paths["/v1/system-status"].Operations![HttpMethod.Put].Responses!.Keys.Should().Equal("200", "400", "401", "403", "409", "413", "415");
        // only someone who is signed in gets the mode of the system
        operations.SelectMany(x => x.Responses!).Should().AllSatisfy(x => (x.Value.Headers?.ContainsKey("System-Mode") ?? false).Should().Be(x.Key != "401"));
        document.Components.Headers!["System-Mode"].Required.Should().BeTrue();
    }

    [Fact]
    public async Task Document_Development_ValidationRulesIncluded()
    {
        // arrange
        using var httpClient = CreateClient("Development");

        // act
        var json = await httpClient.GetStringAsync(DocumentUri, TestContext.Current.CancellationToken);

        // assert
        var (document, _) = OpenApiDocument.Parse(json, OpenApiConstants.Json);
        var schemas = document!.Components!.Schemas!;
        foreach (var username in new[] { schemas["CreateUser"].Properties!["username"], schemas["RegisterUser"].Properties!["username"], schemas["UpdateUser"].Properties!["username"] })
        {
            username.MinLength.Should().Be(User.MinLengthUsername);
            username.MaxLength.Should().Be(User.MaxLengthUsername);
            username.Pattern.Should().Be(User.RegexUsername);
        }
        foreach (var roleName in new[] { schemas["CreateRole"].Properties!["name"], schemas["UpdateRole"].Properties!["name"] })
        {
            roleName.MinLength.Should().Be(1); // not empty
            roleName.MaxLength.Should().Be(Role.MaxLengthName);
            roleName.Pattern.Should().Be(Person.RegexName);
        }
        var address = schemas["UpdateEmailAddress"].Properties!["address"];
        address.MaxLength.Should().Be(EmailAddress.MaxLengthAddress);
        address.Pattern.Should().Be(EmailAddress.RegexAddress);
        schemas["UpdatePhoneNumber"].Properties!["number"].Pattern.Should().Be(PhoneNumber.RegexNumber);
        var message = schemas["UpdateSystemStatus"].Properties!["message"];
        message.MaxLength.Should().Be(SystemStatus.MaxLengthMessage);
        message.Pattern.Should().Be(SystemStatus.RegexMessage);
        schemas["User"].Properties!["username"].MaxLength.Should().BeNull(); // only for input
    }

    // someone who only has the document has to be able to use the api; the rules for the texts are in new-entity.md
    [Fact]
    public async Task Document_Development_EverythingHasText()
    {
        // arrange
        // these don't have all of their texts yet: remove them once they do
        string[] unfinishedTags = ["CldrLocales", "EntityTypes", "IanaTimeZones", "Iso3166Countries", "Me", "MyPreferences", "People", "Permissions", "Roles", "SystemStatus", "UserAccess", "Users"];
        string[] unfinishedParameters = ["Asc", "OrderBy"];
        using var httpClient = CreateClient("Development");

        // act
        var json = await httpClient.GetStringAsync(DocumentUri, TestContext.Current.CancellationToken);

        // assert
        string.Join('\n', OpenApiTexts.FindInternal(json)).Should().BeEmpty();
        var (document, _) = OpenApiDocument.Parse(json, OpenApiConstants.Json);
        var missing = OpenApiTexts.FindMissing(document!).ToList();
        string.Join('\n', missing.Where(x => !unfinishedTags.Contains(x.Tag) && !unfinishedParameters.Contains(x.Parameter)).Select(x => x.Message)).Should().BeEmpty();
        unfinishedTags.Where(tag => !missing.Exists(x => x.Tag == tag && !unfinishedParameters.Contains(x.Parameter))).Should().BeEmpty(because: "tags that are finished can't be an exception");
        unfinishedParameters.Where(parameter => !missing.Exists(x => x.Parameter == parameter)).Should().BeEmpty(because: "parameters that are finished can't be an exception");
    }

    // the frontend's types are generated from this file, so that its build fails if it doesn't match the api
    [Fact]
    public async Task Document_Development_SameAsFileOfFrontend()
    {
        // arrange
        using var httpClient = CreateClient("Development");
        var path = Path.Combine(GetSolutionDirectory(), FrontendDocumentPath);
        var previous = File.Exists(path) ? await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken) : null;

        // act
        // a text of several lines has the line ends of the operating system where the api was built, also inside of the json
        var json = (await httpClient.GetStringAsync(DocumentUri, TestContext.Current.CancellationToken)).ReplaceLineEndings("\n").Replace(@"\r\n", @"\n", StringComparison.Ordinal) + "\n";

        // assert
        if (previous?.ReplaceLineEndings("\n") == json) return;
        await File.WriteAllTextAsync(path, json, TestContext.Current.CancellationToken);
        Assert.Fail($"The api has changed, so this test has updated {FrontendDocumentPath}. Run \"npm run generate\" in src/web and commit the changes, then this test passes.");
    }

    [Fact]
    public async Task SwaggerUi_Development_Status200Ok()
    {
        // arrange
        using var httpClient = CreateClient("Development");

        // act
        using var response = await httpClient.GetAsync(SwaggerUiUri, TestContext.Current.CancellationToken);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(DocumentUri)]
    [InlineData(SwaggerUiUri)]
    public async Task Request_Production_Status401(string requestUri)
    {
        // arrange
        using var httpClient = CreateClient("Production");

        // act
        using var response = await httpClient.GetAsync(requestUri, TestContext.Current.CancellationToken);

        // assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized); // same as any unknown route
    }

    public void Dispose() => _factory.Dispose();

    private static string GetSolutionDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "Desic.slnx"))) directory = directory.Parent ?? throw new InvalidOperationException("The solution directory could not be found");
        return directory.FullName;
    }

    private HttpClient CreateClient(string environment)
        => _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            foreach (var (key, value) in TestTokens.Configuration) builder.UseSetting(key, value); // startup requires authentication settings
        }).CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });
}
