namespace Desic.Application.Users.Preferences.UpdateList;

// replaces all choices for one list; without any value the list is as it is by default
public sealed record UpdateUserListPreference
{
    /// <summary>How many items you want on a page: 1 to 1000. Leave it out to use the default of the website.</summary>
    public int? PageSize { get; init; }
    /// <summary>Columns that you want to see, although the website doesn't show them by default. At most 30 names, each with 1 to 50 characters.</summary>
    public required IReadOnlyList<string> AddedColumns { get; init; }
    /// <summary>Columns that you don't want to see, although the website shows them by default. At most 30 names, each with 1 to 50 characters.</summary>
    public required IReadOnlyList<string> HiddenColumns { get; init; }
}
