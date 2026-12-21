using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Models;
using Desic.Domain.EntityTypes;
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

    internal static IRuleBuilderOptions<T, IReadOnlyList<string>?> ValidEntityTypeKeys<T>(this IRuleBuilder<T, IReadOnlyList<string>?> ruleBuilder)
        => ruleBuilder
            .ValidValueCount()
            .Must(x => x is null || x.All(key => key is not null && SystemEntityTypes.GetByKey(key) is not null)) // an empty value in the address becomes null
            .WithMessage("{PropertyName} must only have keys of existing entity types, e.g. user");

    // without the option nothing deleted is read, so the filter would never find anything
    internal static IRuleBuilderOptions<T, TValue> OnlyWithDeleted<T, TValue>(this IRuleBuilder<T, TValue> ruleBuilder) where T : SoftDeletableFilter
        => ruleBuilder
            .Must((filter, x) => x is null || filter.Deleted != DeletedItems.Exclude)
            .WithMessage($"{{PropertyName}} can only be used with {nameof(SoftDeletableFilter.Deleted)}=Include or {nameof(SoftDeletableFilter.Deleted)}=Only");
}
