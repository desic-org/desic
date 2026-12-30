namespace Desic.Application.Users.SuggestUsername;

public sealed class SuggestUsernameResult
{
    /// <summary>A username that you can register with, if it isn't in use yet. It isn't there if no username can be made from your access token.</summary>
    /// <example>jane.doe</example>
    public string? Username { get; init; }
}
