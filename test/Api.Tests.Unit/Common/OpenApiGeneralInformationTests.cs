using AwesomeAssertions;
using Desic.Api.Common;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using System.ComponentModel;
using System.Reflection;

namespace Desic.Api.Tests.Unit.Common;

public class OpenApiGeneralInformationTests
{
    [Fact]
    public async Task TransformAsync_Document_TitleVersionAndGeneralTextWithoutServers()
    {
        // arrange
        var document = new OpenApiDocument { Info = new OpenApiInfo { Title = "Desic.Api | v1", Version = "1.0.0" }, Servers = [new OpenApiServer { Url = "https://localhost/" }] };

        // act
        await Transform(document);

        // assert
        document.Info.Title.Should().Be("Desic API");
        document.Info.Version.Should().Be("v1");
        var problemTypes = typeof(ProblemTypes).GetFields(BindingFlags.NonPublic | BindingFlags.Static).Where(x => x.IsLiteral).Select(x => (string)x.GetRawConstantValue()!).ToList();
        problemTypes.Should().Contain(ProblemTypes.Down);
        document.Info.Description.Should().ContainAll(problemTypes);
        document.Servers.Should().BeEmpty();
    }

    [Fact]
    public async Task TransformAsync_Tags_DescriptionOfController()
    {
        // arrange
        var document = new OpenApiDocument { Tags = new HashSet<OpenApiTag> { new() { Name = "Described" }, new() { Name = "Plain" }, new() { Name = "Unknown" } } };

        // act
        await Transform(document, NewAction<DescribedController>("Described", "List"), NewAction<DescribedController>("Described", "Get"), NewAction<PlainController>("Plain", "Get"));

        // assert
        document.Tags.ToDictionary(x => x.Name!, x => x.Description).Should().BeEquivalentTo(new Dictionary<string, string?> { ["Described"] = "What it is about.", ["Plain"] = null, ["Unknown"] = null });
    }

    private static ApiDescription NewAction<T>(string controllerName, string actionName)
        => new() { ActionDescriptor = new ControllerActionDescriptor { ControllerName = controllerName, ActionName = actionName, ControllerTypeInfo = typeof(T).GetTypeInfo() } };

    private static Task Transform(OpenApiDocument document, params ApiDescription[] actions)
    {
        var context = new OpenApiDocumentTransformerContext
        {
            DocumentName = "v1",
            DescriptionGroups = [new ApiDescriptionGroup(groupName: null, actions)],
            ApplicationServices = new ServiceCollection().BuildServiceProvider(),
        };
        return new OpenApiGeneralInformation().TransformAsync(document, context, TestContext.Current.CancellationToken);
    }

    [Description("What it is about.")]
    private sealed class DescribedController;

    private sealed class PlainController;
}
