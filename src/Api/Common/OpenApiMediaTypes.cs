using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.Net.Mime;

namespace Desic.Api.Common;

// keeps only application/json where it is one of several: the framework also lists other names of the same (e.g. text/json), and text/plain, which the api never returns
internal sealed class OpenApiMediaTypes : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        KeepJson(operation.RequestBody?.Content);
        foreach (var response in (operation.Responses ?? []).Values) KeepJson(response.Content);
        return Task.CompletedTask;
    }

    private static void KeepJson(IDictionary<string, OpenApiMediaType>? content)
    {
        if (content?.ContainsKey(MediaTypeNames.Application.Json) != true) return;
        foreach (var other in content.Keys.Where(x => x != MediaTypeNames.Application.Json).ToList()) content.Remove(other);
    }
}
