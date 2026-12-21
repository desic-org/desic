using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.People.Get;

public sealed record GetPersonByIdRequest : IRequest<GetPersonByIdRequest, Task<Result<PersonModel>>>
{
    public required CurrentUser CurrentUser { get; init; }
    public DeletedItems Deleted { get; init; }
    public required Guid Id { get; init; }
}
