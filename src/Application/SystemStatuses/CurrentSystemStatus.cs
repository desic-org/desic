using Desic.Domain.SystemStatuses;

namespace Desic.Application.SystemStatuses;

// the mode that counts, which is the strictest one of the record in the database and the configuration
public sealed record CurrentSystemStatus
{
    public required SystemMode Mode { get; init; }
    public required SystemMode MinimumMode { get; init; } // of the configuration, so a less strict one can't be chosen
    public string? Message { get; init; } // of the one whose mode counts; null when it has no text

    // status: null when there is no record
    // when both are equally strict the message of the record counts, except for Down: the database isn't read then, since it can be unavailable
    public static CurrentSystemStatus Create(SystemStatus? status, SystemStatusOptions options)
    {
        var minimumMode = GetKnownMode(options.Mode);
        return status != null && minimumMode != SystemMode.Down && GetKnownMode(status.Mode) >= minimumMode
            ? new() { Mode = GetKnownMode(status.Mode), Message = GetText(status.Message), MinimumMode = minimumMode }
            : new() { Mode = minimumMode, Message = GetText(options.Message), MinimumMode = minimumMode };
    }

    // an empty setting, or only spaces, is the same as none
    private static string? GetText(string? message) => string.IsNullOrWhiteSpace(message) ? null : message;

    // one that this version doesn't know, e.g. after going back to an older version, has to be the strictest one
    private static SystemMode GetKnownMode(SystemMode mode) => Enum.IsDefined(mode) ? mode : SystemMode.Down;
}
