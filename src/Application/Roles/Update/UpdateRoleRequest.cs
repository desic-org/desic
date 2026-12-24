using Desic.Application.Common;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Roles.Update;

public sealed record UpdateRoleRequest : IRequest<UpdateRoleRequest, Task<Result<RoleModel>>>
{
    public required CurrentUser CurrentUser { get; init; }
    public required Guid Id { get; init; }
    public required UpdateRole Model { get; init; }
    public required Guid Version { get; init; } // of the role the changes are based on (RoleModel.Version)
}
