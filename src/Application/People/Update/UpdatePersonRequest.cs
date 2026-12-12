using Desic.Application.Common;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.People.Update;

public sealed record UpdatePersonRequest : IRequest<UpdatePersonRequest, Task<Result<PersonModel>>>
{
    public required CurrentUser CurrentUser { get; init; }
    public required Guid Id { get; init; }
    public required UpdatePerson Model { get; init; }
    public required Guid Version { get; init; } // of the person the changes are based on (PersonModel.Version)
}
