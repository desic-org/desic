using Desic.Api.Controllers.V1;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using Microsoft.OpenApi;
using System.Globalization;
using System.Net.Mime;

namespace Desic.Api.Common;

// describes the error responses as they are actually sent: always problem details (application/problem+json), including the ones
// the framework returns by itself before an action runs (400 for input that can't be bound, 413 for a request body over the size limit and 415 for an unsupported request body)
// and the 503 of SystemModeMiddleware while the system is down
// the <response> of an action replaces the text that all actions share, but only for a status code that the action declares itself
internal sealed class OpenApiProblemResponses : IOpenApiOperationTransformer, IOpenApiSchemaTransformer
{
    // without 404 and 409, because their reason is different for each action
    private static readonly Dictionary<string, string> _descriptions = new()
    {
        ["400"] = "Something in the request is not valid. `errors` has the messages for each value. If it is missing, `detail` says what is wrong.",
        ["401"] = "The access token is missing, not valid or expired.",
        ["403"] = "This is not allowed. `type` and `detail` say why, see Errors.",
        ["412"] = "The item was changed after you got it. Get it again, and make your change to the new version.",
        ["413"] = $"The request body is larger than {ApiControllerBase.MaxRequestBodySize / 1024} KB.",
        ["415"] = "The request body is not sent as JSON. Use the header `Content-Type: application/json`.",
        ["428"] = $"The header `{Headers.Keys.IfMatch}` is missing.",
        ["503"] = "The system is down for maintenance. Try again later.",
    };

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
            if (problemResponse.Description == GetDefaultDescription(statusCode) && _descriptions.TryGetValue(statusCode, out var description)) problemResponse.Description = description;
            if (statusCode == "401")
            {
                problemResponse.Headers ??= new Dictionary<string, IOpenApiHeader>();
                problemResponse.Headers[HeaderNames.WWWAuthenticate] = new OpenApiHeader
                {
                    Description = "Says that an access token is needed, and what is wrong with the one that was sent.",
                    Required = true,
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                };
            }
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
            if (schema.Properties.TryGetValue("type", out var type)) type.Description = "Which error this is. For a 403 and a 503 this can be one of the values under Errors.";
            schema.Properties[GlobalExceptionHandler.ExtensionTraceIdKey] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Identifies this request. Mention it when you report a problem." };
        }
        return Task.CompletedTask;
    }

    // any text is a valid string, other types (e.g. Guid) need to be parsed
    private static bool CanFailToBind(ApiParameterDescription parameter)
        => (parameter.Source == BindingSource.Path || parameter.Source == BindingSource.Query) && parameter.Type != typeof(string);

    private static void AddResponse(OpenApiResponses responses, int statusCode)
        => responses.TryAdd(statusCode.ToString(CultureInfo.InvariantCulture), new OpenApiResponse { Description = ReasonPhrases.GetReasonPhrase(statusCode) });

    // also what the framework uses for a response without a text
    private static string GetDefaultDescription(string statusCode) => ReasonPhrases.GetReasonPhrase(int.Parse(statusCode, CultureInfo.InvariantCulture));
}
