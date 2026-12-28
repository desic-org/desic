using Desic.Application.Common;
using Desic.Application.Common.Models;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Processes.List;

public sealed record ListProcessesRequest : IRequest<ListProcessesRequest, Task<Result<ListProcessesResult>>>
{
    public ProcessesFilter Filter { get; init; } = new();
    public OrderingMethod<ProcessesOrderingProperty> OrderingMethod { get; init; } = OrderingMethod<ProcessesOrderingProperty>.Default;
    public Pagination Pagination { get; init; } = new();
}
