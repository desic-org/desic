namespace Desic.Application.Common.Infrastructure;

internal static class Filters
{
    public const string DescriptionNonNullStringContains = "If non-null a filter will be applied to the query for items with this property whose value contains the supplied value as a substring (not necessarily properly), ignoring case";
    public const string DescriptionNonNullExact = "If non-null a filter will be applied to the query for items with this property whose value matches the supplied value exactly";
    public const string DescriptionNonNullExactIgnoreCase = "If non-null a filter will be applied to the query for items with this property whose value matches the supplied value, ignoring case";

    // the filters that can have more than one value: the same maximum as the number of items a list returns by default, so that looking up items by id doesn't silently miss some
    public const int MaximumValueCount = 50;
    private const string SeveralValues = "Repeat the parameter for more than one value (at most 50): items that match any of them are returned.";
    private const string DateFormat = "A date and time with its offset, e.g. 2026-12-09T15:05:00Z or 2026-12-09T15:05:00-05:00 (write the + of a positive offset as %2B).";

    public const string DescriptionId = $"Only items with this id. {SeveralValues} An id that doesn't exist isn't an error, so compare the result. Without any id nothing is filtered, so don't send a request for an empty list.";
    public const string DescriptionCreatedById = $"Only items created by the user, process, etc. with this id (created.by.id). {SeveralValues}";
    public const string DescriptionCreatedByTypeKey = $"Only items created by something of the entity type with this key (created.by.type.key), e.g. user. {SeveralValues} An unknown key is an error.";
    public const string DescriptionCreatedOnMax = $"Only items created on or before this moment. {DateFormat}";
    public const string DescriptionCreatedOnMin = $"Only items created on or after this moment. {DateFormat}";
    public const string DescriptionModifiedById = $"Only items last modified by the user, process, etc. with this id (modified.by.id). {SeveralValues}";
    public const string DescriptionModifiedByTypeKey = $"Only items last modified by something of the entity type with this key (modified.by.type.key), e.g. user. {SeveralValues} An unknown key is an error.";
    public const string DescriptionModifiedOnMax = $"Only items last modified on or before this moment. {DateFormat}";
    public const string DescriptionModifiedOnMin = $"Only items last modified on or after this moment. {DateFormat} To get what changed since the last time, from a list that can be ordered by ModifiedOn: order by it with the newest first and get all pages. Only then, let the next ModifiedOnMin be a few minutes before the newest modified.on that was received. Expect some items twice. If the list has the option Deleted, use Deleted=Include (needs a permission) to also get what was deleted. Otherwise deleted items are not in the list, and when one is deleted between two pages, another one can be missed. The same happens with a filter whose outcome can change, e.g. a name.";

    private const string WithDeleted = "Only possible with Deleted=Include or Deleted=Only.";
    public const string DescriptionDeleted = "Whether deleted items are returned: Exclude (the default, also when this isn't sent), Include (next to the others, recognizable by their deleted object) or Only. Include and Only need the permission to read deleted items, e.g. users.read-deleted, otherwise the answer is a 403.";
    public const string DescriptionDeletedById = $"Only items deleted by the user, process, etc. with this id (deleted.by.id). {WithDeleted} {SeveralValues}";
    public const string DescriptionDeletedByTypeKey = $"Only items deleted by something of the entity type with this key (deleted.by.type.key), e.g. user. {WithDeleted} {SeveralValues} An unknown key is an error.";
    public const string DescriptionDeletedOnMax = $"Only items deleted on or before this moment. {WithDeleted} {DateFormat}";
    public const string DescriptionDeletedOnMin = $"Only items deleted on or after this moment. {WithDeleted} {DateFormat}";
}
