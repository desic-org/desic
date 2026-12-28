using AwesomeAssertions;
using Desic.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace Desic.Api.Tests.Unit.Common;

public class OpenApiPermissionsTests
{
    public static TheoryData<object[], string> AccessAttributes() => new()
    {
        { [new RequirePermissionAttribute("roles.manage")], "**Permission:** `roles.manage`." },
        { [new RequirePermissionAttribute("roles.read"), new RequirePermissionAttribute("roles.manage")], "**Permission:** `roles.manage` and `roles.read`." },
        { [new AnyRegisteredUserAttribute()], "**Permission:** none, every registered user can call this." },
        { [new AuthorizeAttribute(AuthenticationExtensions.ValidTokenPolicy)], "**Permission:** none, and the caller doesn't have to be registered." },
    };

    [Theory]
    [MemberData(nameof(AccessAttributes))]
    public async Task TransformAsync_AccessAttribute_AddedAfterDescription(object[] metadata, string expected)
    {
        // arrange
        var withoutText = new OpenApiOperation();
        var withText = new OpenApiOperation { Description = "A text." };

        // act
        await Transform(withoutText, metadata);
        await Transform(withText, metadata);

        // assert
        withoutText.Description.Should().Be(expected);
        withText.Description.Should().Be($"A text.\n\n{expected}");
    }

    [Fact]
    public async Task TransformAsync_NoAccessAttribute_DescriptionUnchanged()
    {
        // arrange
        var operation = new OpenApiOperation { Description = "A text." };

        // act
        await Transform(operation, [new AllowAnonymousAttribute()]);

        // assert
        operation.Description.Should().Be("A text.");
    }

    private static Task Transform(OpenApiOperation operation, object[] metadata)
    {
        var context = new OpenApiOperationTransformerContext
        {
            DocumentName = "v1",
            Description = new ApiDescription { ActionDescriptor = new ActionDescriptor { EndpointMetadata = metadata } },
            ApplicationServices = new ServiceCollection().BuildServiceProvider(),
        };
        return new OpenApiPermissions().TransformAsync(operation, context, TestContext.Current.CancellationToken);
    }
}
