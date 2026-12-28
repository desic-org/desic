using Desic.Application.Common;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Roles.RemovePermission;

// succeeds without changing anything if the role doesn't have the permission
public sealed record RemoveRolePermissionRequest : IRequest<RemoveRolePermissionRequest, Task<Result<Success>>>
{
    public required CurrentUser CurrentUser { get; init; } // only for the log
    public required string Permission { get; init; } // not necessarily an existing one, so that ones that no longer exist can be removed
    public required Guid RoleId { get; init; }
}
