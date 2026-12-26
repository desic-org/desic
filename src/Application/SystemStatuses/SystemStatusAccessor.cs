namespace Desic.Application.SystemStatuses;

// the status of the system as it was read at the start of a request (scoped); null when nothing read it, e.g. in a job
// only to refuse early: what counts for a save is the status that is read in its transaction (see SystemModeInterceptor in Infrastructure)
public sealed class SystemStatusAccessor
{
    public CurrentSystemStatus? Status { get; set; }
}
