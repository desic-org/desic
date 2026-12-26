using Desic.Domain.SystemStatuses;

namespace Desic.Application.SystemStatuses;

// for when the database is unavailable, e.g. while it is restored; can only make the system stricter than the record in the database does
// read once, when the application starts: every instance has to restart after a change
public sealed class SystemStatusOptions
{
    public const string SectionName = "SystemStatus";

    public SystemMode Mode { get; set; }
    public string? Message { get; set; }
}
