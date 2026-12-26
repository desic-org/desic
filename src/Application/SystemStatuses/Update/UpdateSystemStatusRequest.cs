using Desic.Application.Common;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.SystemStatuses.Update;

public sealed record UpdateSystemStatusRequest : IRequest<UpdateSystemStatusRequest, Task<Result<SystemStatusModel>>>
{
    public required CurrentUser CurrentUser { get; init; }
    public required UpdateSystemStatus Model { get; init; }
}
