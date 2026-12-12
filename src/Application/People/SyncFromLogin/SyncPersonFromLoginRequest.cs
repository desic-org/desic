using Desic.Application.Common;
using Desic.Application.People.IdentityProvider;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.People.SyncFromLogin;

// applies the values of the caller's access token to the caller's person, if the token is newer than the one applied last for the login and its values differ
// the caller only gets the person and login of its own token: CurrentUser.PersonId and CurrentUser.LoginId
public sealed record SyncPersonFromLoginRequest : IRequest<SyncPersonFromLoginRequest, Task<Result<Success>>>
{
    public required CurrentUser CurrentUser { get; init; }
    public required IdentityProviderProfile Profile { get; init; }
}
