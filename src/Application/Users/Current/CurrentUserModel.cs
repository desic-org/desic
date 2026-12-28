using Desic.Application.Users.Preferences;
using System.Diagnostics.CodeAnalysis;

namespace Desic.Application.Users.Current;

/// <summary>Your own user.</summary>
public class CurrentUserModel : UserModel
{
    public CurrentUserModel() : base() { }
    [SetsRequiredMembers]
    public CurrentUserModel(UserModel user, IEnumerable<string> permissions, UserPreferencesModel preferences)
    {
        Id = user.Id;
        Created = user.Created;
        Modified = user.Modified;
        Deleted = user.Deleted;
        IsActive = user.IsActive;
        Username = user.Username;
        PersonId = user.PersonId;
        DisplayName = user.DisplayName;
        Version = user.Version;
        Preferences = preferences;
        Permissions = [.. permissions.Order(StringComparer.Ordinal)];
    }
    /// <summary>The language and region of your person, e.g. for how a site shows dates.</summary>
    public string? Locale { get; set; } // how the client shows dates to the user, together with the time zone
    /// <summary>The time zone of your person.</summary>
    public string? TimeZone { get; set; }
    /// <summary>The keys of all your permissions, in alphabetical order. <c>GET /v1/me/access</c> shows where each one comes from.</summary>
    public required IReadOnlyList<string> Permissions { get; set; } // e.g. for clients to hide what the user can't do
    /// <summary>What you chose for how you see the website. Change it with the operations of MyPreferences.</summary>
    public required UserPreferencesModel Preferences { get; set; } // how the user wants to see the client
}
