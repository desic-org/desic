using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Desic.Api.Common;

// the successful responses of the action have an ETag header (see Headers.AddResponseHeaderETag, which the action needs to call)
[AttributeUsage(AttributeTargets.Method)]
internal sealed class ReturnsETagAttribute : Attribute
{
}

// describes the headers used to prevent lost updates: the ETag of a response is sent back in the If-Match header of the request that changes the item
internal sealed class OpenApiETags : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var ifMatchParameter = operation.Parameters?.OfType<OpenApiParameter>().SingleOrDefault(x => x.In == ParameterLocation.Header && x.Name == Headers.Keys.IfMatch);
        if (ifMatchParameter != null)
        {
            ifMatchParameter.Description = $"The value of the header `{Headers.Keys.ETag}` of the answer in which you got the item, including the quotes. See Changing an item.";
            ifMatchParameter.Required = true; // optional in the action, so that a missing one results in a 428 instead of a 400
        }

        if (!context.Description.ActionDescriptor.EndpointMetadata.OfType<ReturnsETagAttribute>().Any()) return Task.CompletedTask;
        foreach (var response in (operation.Responses ?? []).Where(x => x.Key.StartsWith('2')).Select(x => x.Value).OfType<OpenApiResponse>())
        {
            response.Headers ??= new Dictionary<string, IOpenApiHeader>();
            response.Headers[Headers.Keys.ETag] = new OpenApiHeader
            {
                Description = $"The version of the item. Send it back in the header `{Headers.Keys.IfMatch}` of an operation that needs it.",
                Required = true,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String },
            };
        }
        return Task.CompletedTask;
    }
}
