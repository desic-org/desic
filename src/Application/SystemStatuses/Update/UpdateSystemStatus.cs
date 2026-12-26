using Desic.Domain.SystemStatuses;

namespace Desic.Application.SystemStatuses.Update;

public sealed record UpdateSystemStatus
{
    public required SystemMode Mode { get; init; }
    public string? Message { get; init; } // for everyone who can sign in; empty or only spaces is the same as none
}
