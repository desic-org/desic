using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Domain.Authorization;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Api.Tests.Functional;

// every endpoint (including ones that aren't controller actions) must state who can call it, see AccessAttributes.cs
public class EndpointAccessTests
{
    [Fact]
    public void Endpoints_All_StateWhoCanCallThemInExactlyOneWay()
    {
        // arrange
        using var factory = new WebApplicationFactory<Program>();
        using var developmentFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development"); // has the most endpoints
            foreach (var (key, value) in TestTokens.Configuration) builder.UseSetting(key, value); // startup requires authentication settings
        });

        // act
        var endpoints = developmentFactory.Services.GetRequiredService<EndpointDataSource>().Endpoints;

        // assert
        endpoints.Should().Contain(x => x.Metadata.GetMetadata<RequirePermissionAttribute>() != null);
        endpoints.Should().AllSatisfy(endpoint =>
        {
            var permissions = endpoint.Metadata.GetOrderedMetadata<RequirePermissionAttribute>();
            bool[] ways =
            [
                permissions.Count > 0,
                endpoint.Metadata.GetMetadata<AnyRegisteredUserAttribute>() != null,
                endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(x => x.Policy == AuthenticationExtensions.ValidTokenPolicy),
                endpoint.Metadata.GetMetadata<IAllowAnonymous>() != null,
            ];
            ways.Count(x => x).Should().Be(1, because: $"{endpoint.DisplayName} must state who can call it in exactly one way");
            permissions.Select(x => x.Permission).Should().BeSubsetOf(Permissions.All, because: $"{endpoint.DisplayName} must use existing permissions");
        });
    }

    // TestServer doesn't enforce the limit, so the endpoint metadata is checked instead
    [Fact]
    public void Endpoints_ControllerActions_LimitTheSizeOfTheRequestBody()
    {
        // arrange
        using var factory = new WebApplicationFactory<Program>();
        using var developmentFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            foreach (var (key, value) in TestTokens.Configuration) builder.UseSetting(key, value);
        });

        // act
        var actions = developmentFactory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(x => x.Metadata.GetMetadata<ControllerActionDescriptor>() != null)
            .ToList();

        // assert
        actions.Should().NotBeEmpty().And.AllSatisfy(endpoint =>
        {
            var limit = endpoint.Metadata.GetMetadata<IRequestSizeLimitMetadata>();
            limit.Should().NotBeNull(because: $"{endpoint.DisplayName} must limit the request body");
        });
    }
}
