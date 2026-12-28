using Desic.Application.Common;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Users.Access.RemovePermission;

// only removes the permission if it was given directly (the user may still have it through a role); succeeds without changing anything if it wasn't
public sealed record RemoveUserPermissionRequest : IRequest<RemoveUserPermissionRequest, Task<Result<Success>>>
{
    public required CurrentUser CurrentUser { get; init; } // only for the log
    public required string Permission { get; init; } // not necessarily an existing one, so that ones that no longer exist can be removed
    public required Guid UserId { get; init; }
}
