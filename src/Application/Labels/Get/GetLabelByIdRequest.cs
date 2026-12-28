using Desic.Application.Common;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Labels.Get;

public sealed record GetLabelByIdRequest : IRequest<GetLabelByIdRequest, Task<Result<LabelModel>>>
{
    public required Guid Id { get; init; }
}
