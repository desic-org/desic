using Desic.Application.Common;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Users.Current;

// the complete answer of GET /v1/me, unlike GetCurrentUserRequest, which runs for every request
public sealed record GetCurrentUserDetailsRequest : IRequest<GetCurrentUserDetailsRequest, Task<Result<CurrentUserModel>>>
{
    public required CurrentUser CurrentUser { get; init; }
}
