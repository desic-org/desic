using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Roles.Get;

public sealed record GetRoleByIdRequest : IRequest<GetRoleByIdRequest, Task<Result<RoleModel>>>
{
    public required CurrentUser CurrentUser { get; init; }
    public DeletedItems Deleted { get; init; }
    public required Guid Id { get; init; }
}
