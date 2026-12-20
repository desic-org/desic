using Desic.Application.Common.Infrastructure;
using FluentValidation;

namespace Desic.Application.Common.Validators;

// the rules of filters that can have more than one value; null (not filtered) is valid
internal static class FilterRules
{
    // an empty list is e.g. ?Id[]=1, which isn't the notation of this api: without an error it would look like nothing was found
    internal static IRuleBuilderOptions<T, IReadOnlyList<TValue>?> ValidValueCount<T, TValue>(this IRuleBuilder<T, IReadOnlyList<TValue>?> ruleBuilder)
        => ruleBuilder
            .Must(x => x is null or { Count: > 0 and <= Filters.MaximumValueCount })
            .WithMessage($"{{PropertyName}} must have 1 to {Filters.MaximumValueCount} values, each as its own parameter");
}
