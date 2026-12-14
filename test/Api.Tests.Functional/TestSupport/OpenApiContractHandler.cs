using Desic.Api.Common;
using Microsoft.OpenApi;
using System.Globalization;
using System.Text.Json;

namespace Desic.Api.Tests.Functional.TestSupport;

// fails the test if a response differs from what the OpenAPI document describes: the status code, required headers, content type and body
// requests to paths that aren't in the document (e.g. health checks, unknown routes) are not checked
public sealed class OpenApiContractHandler(Func<Task<OpenApiDocument>> getDocument) : DelegatingHandler
{
    private readonly Func<Task<OpenApiDocument>> _getDocument = getDocument;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);

        var operation = FindOperation(await _getDocument(), request);
        if (operation == null) return response;

        await response.Content.LoadIntoBufferAsync(cancellationToken); // so the test can read it as well
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var errors = Check(operation, request, response, body).ToList();
        if (errors.Count > 0)
        {
            Assert.Fail($"The response of {request.Method} {request.RequestUri} ({(int)response.StatusCode}) differs from the OpenAPI document:\n- {string.Join("\n- ", errors)}\nBody: {body}");
        }
        return response;
    }

    // like routing: literal segments are case-insensitive and preferred over parameters
    private static OpenApiOperation? FindOperation(OpenApiDocument document, HttpRequestMessage request)
    {
        var segments = request.RequestUri!.AbsolutePath.Trim('/').Split('/');
        return document.Paths
            .Select(x => (Template: x.Key.Trim('/').Split('/'), x.Value.Operations))
            .Where(x => x.Template.Length == segments.Length && x.Template.Zip(segments).All(s => IsParameter(s.First) || s.First.Equals(s.Second, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x => x.Template.Count(IsParameter))
            .Select(x => x.Operations?.GetValueOrDefault(request.Method))
            .FirstOrDefault(x => x != null);

        static bool IsParameter(string segment) => segment.StartsWith('{');
    }

    private static IEnumerable<string> Check(OpenApiOperation operation, HttpRequestMessage request, HttpResponseMessage response, string body)
    {
        if (operation.Responses?.TryGetValue(((int)response.StatusCode).ToString(CultureInfo.InvariantCulture), out var documented) != true) return ["the status code is not documented"];

        var errors = new List<string>();
        foreach (var (name, header) in documented!.Headers ?? new Dictionary<string, IOpenApiHeader>())
        {
            if (header.Required && !response.Headers.Contains(name)) errors.Add($"the required header {name} is missing");
        }

        var hasDocumentedBody = documented.Content is { Count: > 0 };
        if (body.Length == 0)
        {
            if (hasDocumentedBody && !IsBodyOptional(operation, request)) errors.Add("the documented body is missing");
            return errors;
        }
        if (!hasDocumentedBody) return [.. errors, "the body is not documented"];

        var contentType = response.Content.Headers.ContentType?.MediaType ?? string.Empty;
        if (!documented.Content!.TryGetValue(contentType, out var mediaType)) return [.. errors, $"the content type '{contentType}' is not documented"];

        using var json = JsonDocument.Parse(body);
        CheckValue(mediaType.Schema!, json.RootElement, "$", errors);
        return errors;
    }

    // created items are only returned when requested, which a document can't express (see OpenApiCreatedResponses)
    private static bool IsBodyOptional(OpenApiOperation operation, HttpRequestMessage request)
        => operation.Parameters?.Any(x => x.In == ParameterLocation.Header && x.Name == Headers.Keys.Prefer) == true
            && !(request.Headers.TryGetValues(Headers.Keys.Prefer, out var values) && values.Any(Headers.Values.IsPreferRepresentation));

    // supports what the document currently uses; stricter than json schema, since properties that aren't documented are errors
    private static void CheckValue(IOpenApiSchema schema, JsonElement value, string path, List<string> errors)
    {
        if (schema.AllOf is { Count: > 0 } || schema.AnyOf is { Count: > 0 }) throw new NotSupportedException($"allOf and anyOf are not supported by {nameof(OpenApiContractHandler)} yet ({path})");

        if (schema.OneOf is { Count: > 0 } options)
        {
            var matches = options.Count(x =>
            {
                var optionErrors = new List<string>();
                CheckValue(x, value, path, optionErrors);
                return optionErrors.Count == 0;
            });
            if (matches != 1) errors.Add($"{path} matches {matches} of the oneOf schemas");
            return;
        }

        if (schema.Type is { } type && !IsType(type, value))
        {
            errors.Add($"{path} is a {value.ValueKind} instead of {type}");
            return;
        }

        if (schema.Enum is { Count: > 0 } allowed && !allowed.Any(x => x.ToJsonString() == JsonSerializer.Serialize(value))) errors.Add($"{path} is not one of the enum values");

        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                if (schema.Format == "uuid" && !value.TryGetGuid(out _)) errors.Add($"{path} is not a uuid");
                // every date in an answer is in UTC, and RFC 3339 requires to say so
                if (schema.Format == "date-time" && !(value.TryGetDateTime(out var dateTime) && dateTime.Kind == DateTimeKind.Utc)) errors.Add($"{path} is not a date-time in UTC");
                break;
            case JsonValueKind.Array when schema.Items != null:
                foreach (var (index, item) in value.EnumerateArray().Index()) CheckValue(schema.Items, item, $"{path}[{index}]", errors);
                break;
            case JsonValueKind.Object:
                errors.AddRange((schema.Required ?? new HashSet<string>()).Where(x => !value.TryGetProperty(x, out _)).Select(x => $"{path}.{x} is required but missing"));
                foreach (var property in value.EnumerateObject())
                {
                    var propertyPath = $"{path}.{property.Name}";
                    if (schema.Properties?.TryGetValue(property.Name, out var propertySchema) == true) CheckValue(propertySchema, property.Value, propertyPath, errors);
                    else if (schema.AdditionalProperties != null) CheckValue(schema.AdditionalProperties, property.Value, propertyPath, errors);
                    else errors.Add($"{propertyPath} is not documented");
                }
                break;
        }
    }

    private static bool IsType(JsonSchemaType type, JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => type.HasFlag(JsonSchemaType.Null),
        JsonValueKind.True or JsonValueKind.False => type.HasFlag(JsonSchemaType.Boolean),
        JsonValueKind.Number => type.HasFlag(JsonSchemaType.Number) || (type.HasFlag(JsonSchemaType.Integer) && value.TryGetInt64(out _)),
        JsonValueKind.String => type.HasFlag(JsonSchemaType.String),
        JsonValueKind.Array => type.HasFlag(JsonSchemaType.Array),
        JsonValueKind.Object => type.HasFlag(JsonSchemaType.Object),
        _ => false,
    };
}
