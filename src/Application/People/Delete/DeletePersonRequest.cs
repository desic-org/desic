using Desic.Application.Common;
using DispatchR.Abstractions.Send;

namespace Desic.Application.People.Delete;

public sealed record DeletePersonRequest : IRequest<DeletePersonRequest, Task<Result<Success>>>
{
    public required Guid Id { get; init; }
}
