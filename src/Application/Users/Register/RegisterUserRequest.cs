using Desic.Application.Common;
using Desic.Application.People.IdentityProvider;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Users.Register;

// creates a user for the caller and links the caller's login to it
public sealed record RegisterUserRequest : IRequest<RegisterUserRequest, Task<Result<UserModel>>>
{
    public required ExternalIdentity Identity { get; init; }
    public required RegisterUser Model { get; init; }
    // the values of the caller's access token (normalized), which fill the new person
    public IdentityProviderProfile Profile { get; init; } = IdentityProviderProfile.Empty;
}
