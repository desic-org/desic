using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Users.List;

public sealed record ListUsersRequest : IRequest<ListUsersRequest, Task<Result<ListUsersResult>>>
{
    public required CurrentUser CurrentUser { get; init; }
    public UsersFilter Filter { get; init; } = new();
    public OrderingMethod<UsersOrderingProperty> OrderingMethod { get; init; } = OrderingMethod<UsersOrderingProperty>.Default;
    public Pagination Pagination { get; init; } = new();
}
