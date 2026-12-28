using Desic.Application.Common;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Roles.ChangePermissions;

public sealed record ChangeRolePermissionsRequest : IRequest<ChangeRolePermissionsRequest, Task<Result<Success>>>
{
    public required CurrentUser CurrentUser { get; init; }
    public required ChangeRolePermissions Model { get; init; }
    public required Guid RoleId { get; init; }
    public required Guid Version { get; init; } // of the role the changes are based on
}
