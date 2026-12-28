using Desic.Domain.SystemStatuses;

namespace Desic.Application.SystemStatuses.Update;

public sealed record UpdateSystemStatus
{
    public required SystemMode Mode { get; init; }
    /// <summary>Explains the mode to people, in one line. Every active user can see it, and while the system is down also everyone else with a valid access token. An empty message, or one with only spaces, is the same as none.</summary>
    /// <example>We are updating the system. It works again at 18:00 UTC.</example>
    public string? Message { get; init; } // for everyone who can sign in; empty or only spaces is the same as none
}
