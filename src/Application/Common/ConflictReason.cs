namespace Desic.Application.Common;

// why something can't be done in the current state; the Api gives each one its own problem type (ProblemTypes), so that callers can tell them apart
public enum ConflictReason
{
    AlreadyRegistered,
    ChangedConcurrently, // the only one for which it makes sense to repeat the same request
    LastAdministrator,
    PersonHasUser,
    RoleInUse,
    RoleNameExists,
    SystemRole,
    UsernameExists,
}
