using Desic.Application.Common;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Roles.Delete;

public sealed record DeleteRoleRequest : IRequest<DeleteRoleRequest, Task<Result<Success>>>
{
    public required CurrentUser CurrentUser { get; init; } // only for the log
    public required Guid Id { get; init; }
}
