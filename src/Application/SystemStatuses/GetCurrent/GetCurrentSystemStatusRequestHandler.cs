using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Domain.SystemStatuses;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Desic.Application.SystemStatuses.GetCurrent;

// not cached, so that every instance of the api knows a change immediately
public sealed class GetCurrentSystemStatusRequestHandler(IApplicationDbContext dbContext, IOptions<SystemStatusOptions> options) : IRequestHandler<GetCurrentSystemStatusRequest, Task<Result<CurrentSystemStatus>>>
{
    private readonly IApplicationDbContext _dbContext = dbContext;
    private readonly SystemStatusOptions _options = options.Value;

    public async Task<Result<CurrentSystemStatus>> Handle(GetCurrentSystemStatusRequest request, CancellationToken cancellationToken)
    {
        // nothing is stricter than down, so the database doesn't matter then, and it can be unavailable
        var ofConfiguration = CurrentSystemStatus.Create(status: null, _options);
        if (ofConfiguration.Mode == SystemMode.Down) return ofConfiguration;

        var status = await _dbContext.SystemStatuses.SingleOrDefaultAsync(x => x.Id == SystemStatus.SingleId, cancellationToken);
        return CurrentSystemStatus.Create(status, _options);
    }
}
