using Desic.Domain.SystemStatuses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Desic.Api.Common;

// describes the header with the mode of the system, which SystemModeMiddleware adds to every answer to someone who is signed in
internal sealed class OpenApiSystemMode : IOpenApiOperationTransformer
{
    private static readonly string _unauthorized = $"{StatusCodes.Status401Unauthorized}";

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (context.Description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any()) return Task.CompletedTask;

        // stated once, and every response refers to it
        context.Document!.AddComponent<IOpenApiHeader>(Headers.Keys.SystemMode, new OpenApiHeader
        {
            Description = "The mode of the system after this request.",
            Required = true,
            Schema = new OpenApiSchemaReference(nameof(SystemMode), context.Document),
        });
        foreach (var response in (operation.Responses ?? []).Where(x => x.Key != _unauthorized).Select(x => x.Value).OfType<OpenApiResponse>())
        {
            response.Headers ??= new Dictionary<string, IOpenApiHeader>();
            response.Headers[Headers.Keys.SystemMode] = new OpenApiHeaderReference(Headers.Keys.SystemMode, context.Document);
        }
        return Task.CompletedTask;
    }
}
