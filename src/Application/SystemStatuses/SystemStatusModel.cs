using Desic.Application.Common.Extensions;
using Desic.Application.Common.Models;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.SystemStatuses;

namespace Desic.Application.SystemStatuses;

public sealed record SystemStatusModel
{
    /// <summary>The mode that counts now.</summary>
    public required SystemMode Mode { get; init; } // the one that counts
    /// <summary>The least strict mode that is possible now. It comes from the settings of the api, and there is no operation to change it. A less strict mode can be saved, but doesn't count until these settings change.</summary>
    public required SystemMode MinimumMode { get; init; } // of the configuration: a less strict mode can be saved, but it only counts once the configuration allows it
    /// <summary>Explains the mode to people. Only there if the mode has a message.</summary>
    public string? Message { get; init; } // of the one whose mode counts
    /// <summary>Whether you can change the mode. This needs the permission <c>system.manage-mode</c>.</summary>
    public required bool CanChange { get; init; } // whether the caller can change the mode
    /// <summary>When and by whom the mode or the message was last changed. Only there if you can change the mode, and if someone has done that before.</summary>
    public RequiredOnByType? Modified { get; init; } // of the mode that was saved last; null for a caller who can't change the mode, and when it was never changed

    // status: null when there is no record
    internal static SystemStatusModel From(SystemStatus? status, SystemStatusOptions options, CurrentUser caller)
    {
        var current = CurrentSystemStatus.Create(status, options);
        var canChange = caller.HasPermission(Permissions.System.ManageMode);
        return new()
        {
            Mode = current.Mode,
            MinimumMode = current.MinimumMode,
            Message = current.Message,
            CanChange = canChange,
            Modified = canChange ? status?.GetModified() : null,
        };
    }
}
