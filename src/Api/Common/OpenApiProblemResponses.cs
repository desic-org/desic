using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.OpenApi;
using System.Globalization;
using System.Net.Mime;

namespace Desic.Api.Common;

// describes the error responses as they are actually sent: always problem details (application/problem+json), including the ones
// the framework returns by itself before an action runs (400 for input that can't be bound, 413 for a request body over the size limit and 415 for an unsupported request body)
// and the 503 of SystemModeMiddleware while the system is down
internal sealed class OpenApiProblemResponses : IOpenApiOperationTransformer, IOpenApiSchemaTransformer
{
    public async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        operation.Responses ??= [];

        var parameters = context.Description.ParameterDescriptions;
        var hasBody = parameters.Any(x => x.Source == BindingSource.Body);
        if (hasBody || parameters.Any(CanFailToBind)) AddResponse(operation.Responses, StatusCodes.Status400BadRequest);
        if (hasBody) AddResponse(operation.Responses, StatusCodes.Status413PayloadTooLarge);
        if (hasBody) AddResponse(operation.Responses, StatusCodes.Status415UnsupportedMediaType);

        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        if (!metadata.Any(x => x is AllowWhileDownAttribute or IAllowAnonymous)) AddResponse(operation.Responses, StatusCodes.Status503ServiceUnavailable);

        foreach (var (statusCode, response) in operation.Responses)
        {
            if (!(statusCode.StartsWith('4') || statusCode.StartsWith('5')) || response is not OpenApiResponse problemResponse) continue;
            // the errors are optional, so this also describes a 400 without them
            var type = statusCode == "400" ? typeof(ValidationProblemDetails) : typeof(ProblemDetails);
            var schema = await context.GetOrCreateSchemaAsync(type, cancellationToken: cancellationToken);
            context.Document!.AddComponent(type.Name, schema);
            problemResponse.Content = new Dictionary<string, OpenApiMediaType>
            {
                [MediaTypeNames.Application.ProblemJson] = new() { Schema = new OpenApiSchemaReference(type.Name, context.Document) },
            };
        }
    }

    // the trace id is an extension member, so it isn't a property of the types
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        if (context.JsonPropertyInfo is null && context.JsonTypeInfo.Type.IsAssignableTo(typeof(ProblemDetails)))
        {
            schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
            schema.Properties[GlobalExceptionHandler.ExtensionTraceIdKey] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Identifies the request in the logs and traces" };
        }
        return Task.CompletedTask;
    }

    // any text is a valid string, other types (e.g. Guid) need to be parsed
    private static bool CanFailToBind(ApiParameterDescription parameter)
        => (parameter.Source == BindingSource.Path || parameter.Source == BindingSource.Query) && parameter.Type != typeof(string);

    private static void AddResponse(OpenApiResponses responses, int statusCode)
        => responses.TryAdd(statusCode.ToString(CultureInfo.InvariantCulture), new OpenApiResponse { Description = ReasonPhrases.GetReasonPhrase(statusCode) });
}
