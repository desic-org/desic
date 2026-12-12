using Desic.Application.Common;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.People.UpdateContactDetails;

public sealed record UpdateContactDetailsRequest : IRequest<UpdateContactDetailsRequest, Task<Result<PersonModel>>>
{
    public required CurrentUser CurrentUser { get; init; }
    public required Guid PersonId { get; init; }
    public required UpdateContactDetails Model { get; init; }
    public required Guid Version { get; init; } // of the person the changes are based on (PersonModel.Version)
}
