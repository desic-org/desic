namespace Desic.Application.Common.Infrastructure;

internal static class Filters
{
    // the filters that can have more than one value: the same maximum as the number of items a list returns by default, so that looking up items by id doesn't silently miss some
    public const int MaximumValueCount = 50;

    // the texts below are for people who call the api, see new-entity.md (OpenAPI Texts)
    public const string SeveralValues = "Repeat the parameter for more than one value (at most 50). You then get the items that match any of them.";
    private const string UnknownKey = "An unknown key is an error. Use `GET /v1/entity-types` to see all keys.";
    private const string DateFormat = "Use a date and time with its offset, e.g. `2026-12-09T15:05:00Z` or `2026-12-09T15:05:00-05:00`. Write the `+` of a positive offset as `%2B`.";

    public const string DescriptionId = $"Only items with this id. {SeveralValues} An id that doesn't exist is not an error, so check which items you got. Without an id you get all items, so don't send the request if you have no ids to look for.";
    public const string DescriptionCreatedById = $"Only items that were created by the user, or the part of the system, with this id. It is the `created.by.id` of an item. {SeveralValues}";
    public const string DescriptionCreatedByTypeKey = $"Only items that were created by something of this entity type, e.g. `user`. It is the `created.by.type.key` of an item. {SeveralValues} {UnknownKey}";
    public const string DescriptionCreatedOnMax = $"Only items that were created at this moment or earlier. {DateFormat}";
    public const string DescriptionCreatedOnMin = $"Only items that were created at this moment or later. {DateFormat}";
    public const string DescriptionModifiedById = $"Only items that were last changed by the user, or the part of the system, with this id. It is the `modified.by.id` of an item. {SeveralValues}";
    public const string DescriptionModifiedByTypeKey = $"Only items that were last changed by something of this entity type, e.g. `user`. It is the `modified.by.type.key` of an item. {SeveralValues} {UnknownKey}";
    public const string DescriptionModifiedOnMax = $"Only items that were last changed at this moment or earlier. {DateFormat}";
    public const string DescriptionModifiedOnMin = $"Only items that were last changed at this moment or later. {DateFormat} To get what changed since the last time, see Getting only what changed.";

    private const string WithDeleted = "Only possible with `Deleted=Include` or `Deleted=Only`.";
    public const string DescriptionDeleted = "Whether you also get deleted items. `Exclude` is the default and leaves them out. `Include` returns them next to the others, and only they have `deleted`. `Only` returns nothing else. `Include` and `Only` need an extra permission, e.g. `users.read-deleted` for users. Without it, the answer is a 403.";
    public const string DescriptionDeletedById = $"Only items that were deleted by the user, or the part of the system, with this id. It is the `deleted.by.id` of an item. {WithDeleted} {SeveralValues}";
    public const string DescriptionDeletedByTypeKey = $"Only items that were deleted by something of this entity type, e.g. `user`. It is the `deleted.by.type.key` of an item. {WithDeleted} {SeveralValues} {UnknownKey}";
    public const string DescriptionDeletedOnMax = $"Only items that were deleted at this moment or earlier. {WithDeleted} {DateFormat}";
    public const string DescriptionDeletedOnMin = $"Only items that were deleted at this moment or later. {WithDeleted} {DateFormat}";
}
