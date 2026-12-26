using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Domain.SystemStatuses;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Desic.Application.SystemStatuses.Get;

public sealed class GetSystemStatusRequestHandler(IApplicationDbContext dbContext, IOptions<SystemStatusOptions> options) : IRequestHandler<GetSystemStatusRequest, Task<Result<SystemStatusModel>>>
{
    private readonly IApplicationDbContext _dbContext = dbContext;
    private readonly SystemStatusOptions _options = options.Value;

    public async Task<Result<SystemStatusModel>> Handle(GetSystemStatusRequest request, CancellationToken cancellationToken)
    {
        var status = await _dbContext.SystemStatuses.SingleOrDefaultAsync(x => x.Id == SystemStatus.SingleId, cancellationToken);
        return SystemStatusModel.From(status, _options, request.CurrentUser);
    }
}
