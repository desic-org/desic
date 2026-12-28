using Desic.Application.Common;
using Desic.Application.Common.Models;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Labels.List;

public sealed record ListLabelsRequest : IRequest<ListLabelsRequest, Task<Result<ListLabelsResult>>>
{
    public LabelsFilter Filter { get; init; } = new();
    public OrderingMethod<LabelsOrderingProperty> OrderingMethod { get; init; } = OrderingMethod<LabelsOrderingProperty>.Default;
    public Pagination Pagination { get; init; } = new();
}
