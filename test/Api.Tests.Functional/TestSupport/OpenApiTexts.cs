using Desic.Api.Common;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.OpenApi;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Desic.Api.Tests.Functional.TestSupport;

// finds what has no text in the OpenAPI document, or an example that isn't valid; whether a text is true can't be checked
internal static partial class OpenApiTexts
{
    // Parameter: only for a parameter without a description
    internal sealed record Missing(string Tag, string Message, string? Parameter = null);

    internal static IEnumerable<Missing> FindMissing(OpenApiDocument document)
        => [
            .. (document.Tags ?? new HashSet<OpenApiTag>()).Where(x => string.IsNullOrWhiteSpace(x.Description)).Select(x => new Missing(x.Name!, $"The tag {x.Name} has no description")),
            .. document.Paths.SelectMany(path => path.Value.Operations!.SelectMany(x => FindMissing(x.Value, name: $"{x.Key} {path.Key}"))),
        ];

    // the names of classes and files, and other words that mean nothing to someone who only knows the api
    internal static IEnumerable<string> FindInternal(string json)
    {
        using var document = JsonDocument.Parse(json);
        return [.. GetTexts(document.RootElement).SelectMany(text => InternalWords().Matches(text).Select(x => $"'{x.Value}' is internal: {text}")).Distinct()];
    }

    private static IEnumerable<Missing> FindMissing(OpenApiOperation operation, string name)
    {
        var tag = operation.Tags!.Single().Name!;

        if (string.IsNullOrWhiteSpace(operation.Summary)) yield return new(tag, $"{name} has no summary");
        var description = operation.Description ?? string.Empty;
        var permission = description.IndexOf(OpenApiPermissions.Label, StringComparison.Ordinal);
        if (string.IsNullOrWhiteSpace(permission < 0 ? description : description[..permission])) yield return new(tag, $"{name} has no description, apart from the permission");

        foreach (var parameter in (operation.Parameters ?? []).Where(x => string.IsNullOrWhiteSpace(x.Description)))
        {
            yield return new(tag, $"The parameter {parameter.Name} of {name} has no description", parameter.Name);
        }

        foreach (var (statusCode, response) in (operation.Responses ?? []).Where(x => x.Key[0] is '4' or '5'))
        {
            var isMissing = string.IsNullOrWhiteSpace(response.Description) || response.Description == ReasonPhrases.GetReasonPhrase(int.Parse(statusCode, CultureInfo.InvariantCulture));
            if (isMissing) yield return new(tag, $"The {statusCode} of {name} has no description");
        }

        foreach (var error in (operation.RequestBody?.Content?.Values ?? []).SelectMany(x => FindExampleErrors(x.Schema!, path: $"The body of {name}: $")))
        {
            yield return new(tag, error);
        }
    }

    // every text needs an example, but not the values of an enum, and dates
    private static IEnumerable<string> FindExampleErrors(IOpenApiSchema schema, string path)
    {
        if (schema.Items != null) return FindExampleErrors(schema.Items, $"{path}[]");

        return (schema.Properties ?? new Dictionary<string, IOpenApiSchema>()).SelectMany(x =>
        {
            var (name, property) = x;
            var propertyPath = $"{path}.{name}";
            var isText = property.Type?.HasFlag(JsonSchemaType.String) == true && property.Enum is not { Count: > 0 } && property.Format is null;
            return isText ? CheckExample(property, propertyPath) : FindExampleErrors(property, propertyPath);
        });
    }

    private static IEnumerable<string> CheckExample(IOpenApiSchema property, string path)
    {
#pragma warning disable CS0618 // ASP.NET Core still writes an <example> as "example" instead of "examples"
        var value = property.Example;
#pragma warning restore CS0618
        if (value?.GetValueKind() != JsonValueKind.String) return [$"{path} has no example"];

        var example = value.GetValue<string>();
        var isValid = example.Length >= (property.MinLength ?? 0) && example.Length <= (property.MaxLength ?? int.MaxValue)
            && (property.Pattern is null || Regex.IsMatch(example, property.Pattern, RegexOptions.None, TimeSpan.FromSeconds(1)));
        return isValid ? [] : [$"{path} has an example that isn't valid: {example}"];
    }

    private static IEnumerable<string> GetTexts(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().SelectMany(x => x.Name is "title" or "summary" or "description" && x.Value.ValueKind == JsonValueKind.String ? [x.Value.GetString()!] : GetTexts(x.Value)),
        JsonValueKind.Array => element.EnumerateArray().SelectMany(GetTexts),
        _ => [],
    };

    [GeneratedRegex(@"\b\w+(Controller|Handler|Validator|DbContext|Middleware|Interceptor|Seeder|Request|Filter|Model)\b|\bDesic\.\w+|\b(?i:Keycloak|BFF)\b|[\w-]+\.(cs|ps1|md)\b", RegexOptions.CultureInvariant)]
    private static partial Regex InternalWords();
}
