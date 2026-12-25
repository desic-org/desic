namespace Desic.Application.Users.Preferences.UpdateList;

// replaces all choices for one list; without any value the list is as it is by default
public sealed record UpdateUserListPreference
{
    public int? PageSize { get; init; }
    public required IReadOnlyList<string> AddedColumns { get; init; }
    public required IReadOnlyList<string> HiddenColumns { get; init; }
}
