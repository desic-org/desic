using Desic.Domain.SystemStatuses;

namespace Desic.Application.SystemStatuses;

// a save that the mode of the system doesn't allow; an exception instead of an Error, so that no use case can forget to check the mode
// the api turns it into the answer that says so; a job has to decide itself whether to try again later
public sealed class SystemModeException(SystemMode mode, string? userMessage) : Exception($"The mode of the system ({mode}) doesn't allow this change")
{
    public SystemMode Mode { get; } = mode;
    public string? UserMessage { get; } = userMessage; // what the users see about the mode
}
