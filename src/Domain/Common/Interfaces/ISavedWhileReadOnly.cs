namespace Desic.Domain.Common.Interfaces;

// for entities that can also be saved while the system is read-only (see SystemModeInterceptor in Infrastructure): only for what a user chose for themselves and nothing else depends on
// a save that also changes something else is still refused
public interface ISavedWhileReadOnly
{
}
