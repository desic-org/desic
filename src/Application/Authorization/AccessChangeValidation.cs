using Desic.Domain.Authorization;
using FluentValidation;

namespace Desic.Application.Authorization;

// the rules for the lists of a request that changes several roles or permissions at once; the OpenAPI document can't show the rules of a list, so its texts have them as well
// use ItemsAreChecked for the rules of the items: every failing one adds a failure, so a very long list would otherwise cost far more to check and to report than to send
internal static class AccessChangeValidation
{
    internal const int MaxItems = 100;

    internal static IRuleBuilderOptions<T, IReadOnlyList<TItem>> ValidList<T, TItem>(this IRuleBuilderInitial<T, IReadOnlyList<TItem>> rule)
        => rule.Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(x => x.Count <= MaxItems).WithMessage($"This list can have at most {MaxItems} items")
            .Must(x => x.Distinct().Count() == x.Count).WithMessage("An item can only be in the list once");

    internal static bool ItemsAreChecked<TItem>(this IReadOnlyList<TItem>? items) => items?.Count <= MaxItems;

    // what is also in the list of what to add
    internal static IRuleBuilderOptions<T, IReadOnlyList<TItem>> NotAdded<T, TItem>(this IRuleBuilder<T, IReadOnlyList<TItem>> rule, Func<T, IReadOnlyList<TItem>?> added)
        => rule.Must((model, x) => !x.Intersect(added(model) ?? []).Any()).WithMessage("An item can't be both added and removed");

    // without CascadeMode.Stop in both functions below, because for the items of a list it stops at the first wrong item, and then the others aren't reported
    internal static IRuleBuilderOptions<T, string> ExistingPermission<T>(this IRuleBuilder<T, string> rule)
        => rule.PermissionToRemove()
            .Must(x => string.IsNullOrWhiteSpace(x) || x.Length > Permissions.MaxLength || Permissions.All.Contains(x)).WithMessage("The permission '{PropertyValue}' does not exist"); // never with a very long value

    // one that no longer exists can still be removed
    internal static IRuleBuilderOptions<T, string> PermissionToRemove<T>(this IRuleBuilder<T, string> rule) => rule.NotEmpty().MaximumLength(Permissions.MaxLength);
}
