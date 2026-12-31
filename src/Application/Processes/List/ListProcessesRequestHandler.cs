using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Processes.List;

public sealed class ListProcessesRequestHandler(ILogger<ListProcessesRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<ListProcessesRequest, Task<Result<ListProcessesResult>>>
{
    private readonly ILogger<ListProcessesRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;
    internal const bool IncludeTotalCountAllowed = true;
    private const int LogEventId = LogEvents.ListProcesses;
    internal const int MaximumAllowedCount = 100;

    public async Task<Result<ListProcessesResult>> Handle(ListProcessesRequest request, CancellationToken cancellationToken)
    {
        var pagination = request.Pagination.Sanitize(settings: GetRequestSanitizationSettings());

        var query = _dbContext.Processes.WhereNotDeleted().ApplyFilter(filter: request.Filter).OrderBy(orderingMethod: request.OrderingMethod).SelectToModel();
        return await query.ToListResultAsync<ProcessModel, ListProcessesResult>(pagination: pagination, cancellationToken: cancellationToken);
    }

    private PaginationSanitizationSettings GetRequestSanitizationSettings() =>
        new()
        {
            IncludeTotalCountAllowed = IncludeTotalCountAllowed,
            MaximumAllowedCount = MaximumAllowedCount,
            Logger = _logger,
            LogEventId = LogEventId
        };
}
