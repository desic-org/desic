using Desic.Application.Common;
using DispatchR.Abstractions.Send;

namespace Desic.Application.People.Create;

public sealed record CreatePersonRequest : IRequest<CreatePersonRequest, Task<Result<CreatePersonResult>>>
{
    public required CreatePerson Model { get; init; }
    public bool ReturnRepresentation { get; init; }
}
