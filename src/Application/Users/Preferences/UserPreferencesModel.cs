using Desic.Domain.UserAppearances;
using Desic.Domain.UserListPreferences;

namespace Desic.Application.Users.Preferences;

// only what the user chose: the frontend knows the defaults
public sealed record UserPreferencesModel
{
    public UserAppearanceModel? Appearance { get; init; } // null when nothing was chosen
    public required IReadOnlyList<UserListPreferenceModel> Lists { get; init; }
}

public sealed record UserAppearanceModel
{
    public required MainColor MainColor { get; init; }
    public required Theme Theme { get; init; }
}

public sealed record UserListPreferenceModel
{
    public required string List { get; init; } // e.g. people
    public int? PageSize { get; init; }
    public required IReadOnlyList<string> AddedColumns { get; init; } // shown, although they aren't by default
    public required IReadOnlyList<string> HiddenColumns { get; init; } // not shown, although they are by default

    internal static UserListPreferenceModel From(UserListPreference from)
        => new() { AddedColumns = from.AddedColumns, HiddenColumns = from.HiddenColumns, List = from.List, PageSize = from.PageSize };
}
