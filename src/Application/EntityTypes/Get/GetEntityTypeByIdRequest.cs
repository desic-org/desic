using Desic.Application.Common;
using DispatchR.Abstractions.Send;

namespace Desic.Application.EntityTypes.Get;

public sealed record GetEntityTypeByIdRequest : IRequest<GetEntityTypeByIdRequest, Task<Result<EntityTypeModel>>>
{
    public required Guid Id { get; init; }
}
