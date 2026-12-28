using Desic.Application.Common;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Processes.Get;

public sealed record GetProcessByIdRequest : IRequest<GetProcessByIdRequest, Task<Result<ProcessModel>>>
{
    public required Guid Id { get; init; }
}
