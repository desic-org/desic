using Desic.Application.Common;
using Desic.Application.Common.Models;
using DispatchR.Abstractions.Send;

namespace Desic.Application.People.List;

public sealed record ListPeopleRequest : IRequest<ListPeopleRequest, Task<Result<ListPeopleResult>>>
{
    public PeopleFilter Filter { get; init; } = new();
    public OrderingMethod<PeopleOrderingProperty> OrderingMethod { get; init; } = OrderingMethod<PeopleOrderingProperty>.Default;
    public Pagination Pagination { get; init; } = new();
}
