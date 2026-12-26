using Desic.Application.Common.Extensions;
using Desic.Application.Common.Models;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.SystemStatuses;

namespace Desic.Application.SystemStatuses;

public sealed record SystemStatusModel
{
    public required SystemMode Mode { get; init; } // the one that counts
    public required SystemMode MinimumMode { get; init; } // of the configuration: a less strict mode can be saved, but it only counts once the configuration allows it
    public string? Message { get; init; } // of the one whose mode counts
    public required bool CanChange { get; init; } // whether the caller can change the mode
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
