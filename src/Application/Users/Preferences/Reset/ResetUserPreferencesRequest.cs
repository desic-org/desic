using Desic.Application.Common;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Users.Preferences.Reset;

// removes everything that the caller chose, so that the defaults apply again
public sealed record ResetUserPreferencesRequest : IRequest<ResetUserPreferencesRequest, Task<Result<Success>>>
{
    public required CurrentUser CurrentUser { get; init; }
}
