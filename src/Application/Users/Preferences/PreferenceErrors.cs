using Desic.Application.Common;

namespace Desic.Application.Users.Preferences;

internal static class PreferenceErrors
{
    // by another request of the same user, e.g. from another window: it saved the first choice, or removed all of them, after this request looked for it
    internal static ConflictError ChangedConcurrently() => new(ConflictReason.ChangedConcurrently, "Your preferences were changed in another window at the same moment, try again");
}
