using Desic.Application.Users.Preferences;
using System.Diagnostics.CodeAnalysis;

namespace Desic.Application.Users.Current;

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
    public string? Locale { get; set; } // how the client shows dates to the user, together with the time zone
    public string? TimeZone { get; set; }
    public required IReadOnlyList<string> Permissions { get; set; } // e.g. for clients to hide what the user can't do
    public required UserPreferencesModel Preferences { get; set; } // how the user wants to see the client
}
