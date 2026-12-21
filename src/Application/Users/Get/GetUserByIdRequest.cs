using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Users.Current;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Users.Get;

public sealed record GetUserByIdRequest : IRequest<GetUserByIdRequest, Task<Result<UserModel>>>
{
    public required CurrentUser CurrentUser { get; init; }
    public DeletedItems Deleted { get; init; }
    public required Guid Id { get; init; }
}
