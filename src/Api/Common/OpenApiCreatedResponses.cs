using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Desic.Api.Common;

// describes what every 201 response has in common: the headers and, for actions with a Prefer header parameter, when there is a body
// (OpenAPI has no way to mark a response body as optional, so that can only be explained in the description)
internal sealed class OpenApiCreatedResponses : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (operation.Responses is null || !operation.Responses.TryGetValue("201", out var value) || value is not OpenApiResponse response) return Task.CompletedTask;

        response.Headers ??= new Dictionary<string, IOpenApiHeader>();
        response.Headers["Location"] = new OpenApiHeader
        {
            Description = "The path of the created item, without the name of the server.",
            Required = true,
            Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uri-reference" },
        };
        response.Headers[Headers.Keys.EntityId] = new OpenApiHeader
        {
            Description = "The id of the created item.",
            Required = true,
            Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" },
        };

        var preferParameter = operation.Parameters?.OfType<OpenApiParameter>().SingleOrDefault(x => x.In == ParameterLocation.Header && x.Name == Headers.Keys.Prefer);
        if (preferParameter != null)
        {
            preferParameter.Description = $"Send `{Headers.Values.PreferRepresentation}` to get the created item in the answer.";
            response.Description = $"The item is created. The answer only has a body if you ask for it with `{Headers.Keys.Prefer}: {Headers.Values.PreferRepresentation}`.";
        }
        return Task.CompletedTask;
    }
}
