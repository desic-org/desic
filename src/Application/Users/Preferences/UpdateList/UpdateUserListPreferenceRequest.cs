using Desic.Application.Common;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Users.Preferences.UpdateList;

public sealed record UpdateUserListPreferenceRequest : IRequest<UpdateUserListPreferenceRequest, Task<Result<Success>>>
{
    public required CurrentUser CurrentUser { get; init; }
    public required string List { get; init; }
    public required UpdateUserListPreference Model { get; init; }
}
