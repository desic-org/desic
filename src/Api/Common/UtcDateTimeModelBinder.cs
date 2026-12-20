using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Desic.Api.Common;

// reads every date with a time from the address (e.g. ?CreatedOnMin=...) and converts it to UTC; a date in a header or a form, which no endpoint has, would also be read by it, but a json body is read by the serializer
// the framework accepts whatever .NET can parse: 09/12/2026 15:00Z as September 12, 15:05Z as today, and a date without an offset, which can't be converted
// it also ignores an empty value and all values after the first, which for a date would silently return too much
internal sealed partial class UtcDateTimeModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var name = bindingContext.ModelName;
        var values = bindingContext.ValueProvider.GetValue(name);
        if (values == ValueProviderResult.None) return Task.CompletedTask;

        bindingContext.ModelState.SetModelValue(name, values);
        if (values.Length == 1 && DateTimeWithOffset().IsMatch(values.FirstValue!) && DateTimeOffset.TryParse(values.FirstValue, CultureInfo.InvariantCulture, out var value))
            bindingContext.Result = ModelBindingResult.Success(value.UtcDateTime);
        else
            bindingContext.ModelState.TryAddModelError(name, $"{name} must be one date and time with its offset, e.g. 2026-12-09T15:05:00Z or 2026-12-09T15:05:00-05:00 (in an address, write the + of a positive offset as %2B)");
        return Task.CompletedTask;
    }

    [GeneratedRegex(@"^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(\.[0-9]+)?(Z|[+-][0-9]{2}:[0-9]{2})\z", RegexOptions.CultureInvariant)]
    private static partial Regex DateTimeWithOffset();
}

internal sealed class UtcDateTimeModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
        => context.Metadata.UnderlyingOrModelType == typeof(DateTime) ? new UtcDateTimeModelBinder() : null;
}
