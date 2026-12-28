using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;

namespace Desic.Application.Users.Access.Get;

public sealed class GetUserAccessRequestHandler(IApplicationDbContext dbContext) : IRequestHandler<GetUserAccessRequest, Task<Result<UserAccessModel>>>
{
    private readonly IApplicationDbContext _dbContext = dbContext;

    public async Task<Result<UserAccessModel>> Handle(GetUserAccessRequest request, CancellationToken cancellationToken)
    {
        var access = await _dbContext.GetUserAccessAsync(request.UserId, cancellationToken);
        return access == null ? UserErrors.NotFound(request.UserId) : access;
    }
}
