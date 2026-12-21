using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Roles.List;

public sealed record ListRolesRequest : IRequest<ListRolesRequest, Task<Result<ListRolesResult>>>
{
    public required CurrentUser CurrentUser { get; init; }
    public RolesFilter Filter { get; init; } = new();
    public OrderingMethod<RolesOrderingProperty> OrderingMethod { get; init; } = OrderingMethod<RolesOrderingProperty>.Default;
    public Pagination Pagination { get; init; } = new();
}
