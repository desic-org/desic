using Desic.Application.Common;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Users.Preferences.UpdateAppearance;

public sealed record UpdateUserAppearanceRequest : IRequest<UpdateUserAppearanceRequest, Task<Result<Success>>>
{
    public required CurrentUser CurrentUser { get; init; }
    public required UpdateUserAppearance Model { get; init; }
}
