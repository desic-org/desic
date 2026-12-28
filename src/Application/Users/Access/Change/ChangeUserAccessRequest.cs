using Desic.Application.Common;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Users.Access.Change;

public sealed record ChangeUserAccessRequest : IRequest<ChangeUserAccessRequest, Task<Result<Success>>>
{
    public required CurrentUser CurrentUser { get; init; }
    public required ChangeUserAccess Model { get; init; }
    public required Guid UserId { get; init; }
    public required Guid Version { get; init; } // of the access the changes are based on (UserAccessModel.Version)
}
