using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Desic.Api.Common;

// adds who can call an operation to the end of its description, from the attributes that also protect it (see AccessAttributes)
// what depends on the record or on a parameter (e.g. Deleted=Include) isn't in an attribute, so the text of the operation has to say that itself
internal sealed class OpenApiPermissions : IOpenApiOperationTransformer
{
    internal const string Label = "**Permission:**";

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (Describe(context.Description.ActionDescriptor.EndpointMetadata) is { } text)
        {
            operation.Description = string.IsNullOrEmpty(operation.Description) ? $"{Label} {text}" : $"{operation.Description}\n\n{Label} {text}";
        }
        return Task.CompletedTask;
    }

    private static string? Describe(IList<object> metadata)
    {
        var permissions = metadata.OfType<RequirePermissionAttribute>().Select(x => $"`{x.Permission}`").Order(StringComparer.Ordinal).ToList();
        if (permissions.Count > 0) return $"{string.Join(" and ", permissions)}.";
        if (metadata.OfType<AnyRegisteredUserAttribute>().Any()) return "none, every registered user can call this.";
        if (metadata.OfType<IAuthorizeData>().Any(x => x.Policy == AuthenticationExtensions.ValidTokenPolicy)) return "none, and the caller doesn't have to be registered.";
        return null;
    }
}
