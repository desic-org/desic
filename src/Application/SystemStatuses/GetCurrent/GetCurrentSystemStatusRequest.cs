using Desic.Application.Common;
using DispatchR.Abstractions.Send;

namespace Desic.Application.SystemStatuses.GetCurrent;

// for every request of the api, also of someone who isn't registered
public sealed record GetCurrentSystemStatusRequest : IRequest<GetCurrentSystemStatusRequest, Task<Result<CurrentSystemStatus>>>
{
}
