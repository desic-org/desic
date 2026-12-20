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
    public const string DescriptionCreatedOnMax = $"Only items created on or before this moment. {DateFormat}";
    public const string DescriptionCreatedOnMin = $"Only items created on or after this moment. {DateFormat}";
    public const string DescriptionModifiedOnMax = $"Only items last modified on or before this moment. {DateFormat}";
    public const string DescriptionModifiedOnMin = $"Only items last modified on or after this moment. {DateFormat}";
}
