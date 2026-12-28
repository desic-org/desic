using Desic.Domain.UserAppearances;
using Desic.Domain.UserListPreferences;

namespace Desic.Application.Users.Preferences;

// only what the user chose: the frontend knows the defaults
public sealed record UserPreferencesModel
{
    /// <summary>The colors that you chose. Only there if you chose them.</summary>
    public UserAppearanceModel? Appearance { get; init; } // null when nothing was chosen
    /// <summary>What you chose for each list. A list for which you never chose anything is not in it.</summary>
    public required IReadOnlyList<UserListPreferenceModel> Lists { get; init; }
}

public sealed record UserAppearanceModel
{
    public required MainColor MainColor { get; init; }
    public required Theme Theme { get; init; }
}

public sealed record UserListPreferenceModel
{
    /// <summary>The name of the list, e.g. <c>people</c>.</summary>
    public required string List { get; init; } // e.g. people
    /// <summary>How many items you want on a page. Only there if you chose this.</summary>
    public int? PageSize { get; init; }
    /// <summary>Columns that you want to see, although the website doesn't show them by default.</summary>
    public required IReadOnlyList<string> AddedColumns { get; init; } // shown, although they aren't by default
    /// <summary>Columns that you don't want to see, although the website shows them by default.</summary>
    public required IReadOnlyList<string> HiddenColumns { get; init; } // not shown, although they are by default

    internal static UserListPreferenceModel From(UserListPreference from)
        => new() { AddedColumns = from.AddedColumns, HiddenColumns = from.HiddenColumns, List = from.List, PageSize = from.PageSize };
}
