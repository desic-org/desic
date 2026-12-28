using AwesomeAssertions;
using Desic.Api.Common;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace Desic.Api.Tests.Unit.Common;

public class OpenApiMediaTypesTests
{
    [Fact]
    public async Task TransformAsync_SeveralMediaTypes_OnlyJsonKept()
    {
        // arrange
        var operation = new OpenApiOperation
        {
            RequestBody = new OpenApiRequestBody { Content = NewContent("application/json", "text/json", "application/*+json") },
            Responses = new OpenApiResponses
            {
                ["200"] = new OpenApiResponse { Content = NewContent("text/plain", "application/json", "text/json") },
                ["204"] = new OpenApiResponse(),
                ["400"] = new OpenApiResponse { Content = NewContent("application/problem+json") },
            },
        };
        var context = new OpenApiOperationTransformerContext
        {
            DocumentName = "v1",
            Description = new ApiDescription { ActionDescriptor = new ActionDescriptor() },
            ApplicationServices = new ServiceCollection().BuildServiceProvider(),
        };

        // act
        await new OpenApiMediaTypes().TransformAsync(operation, context, TestContext.Current.CancellationToken);

        // assert
        operation.RequestBody.Content!.Keys.Should().Equal("application/json");
        operation.Responses["200"].Content!.Keys.Should().Equal("application/json");
        operation.Responses["204"].Content.Should().BeNullOrEmpty();
        operation.Responses["400"].Content!.Keys.Should().Equal("application/problem+json"); // there is no application/json to keep
    }

    private static Dictionary<string, OpenApiMediaType> NewContent(params string[] mediaTypes) => mediaTypes.ToDictionary(x => x, _ => new OpenApiMediaType());
}
