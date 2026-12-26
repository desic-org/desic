using Desic.Application.Common;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.SystemStatuses.Get;

public sealed record GetSystemStatusRequest : IRequest<GetSystemStatusRequest, Task<Result<SystemStatusModel>>>
{
    public required CurrentUser CurrentUser { get; init; }
}
