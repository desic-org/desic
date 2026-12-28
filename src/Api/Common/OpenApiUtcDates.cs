using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Desic.Api.Common;

// "date-time" allows any offset, so this says that every date with a time in a response or a body is in UTC; a date in an address can have another offset (UtcDateTimeModelBinder), its parameter describes that
internal sealed class OpenApiUtcDates : IOpenApiSchemaTransformer
{
    internal const string Description = "In UTC, e.g. `2026-12-09T15:05:00Z`.";

    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        if (schema.Format == "date-time" && (context.ParameterDescription is null || context.ParameterDescription.Source == BindingSource.Body)) schema.Description ??= Description;
        return Task.CompletedTask;
    }
}
