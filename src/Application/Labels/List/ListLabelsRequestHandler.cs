using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Labels.List;

public sealed class ListLabelsRequestHandler(ILogger<ListLabelsRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<ListLabelsRequest, Task<Result<ListLabelsResult>>>
{
    private readonly ILogger<ListLabelsRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;
    internal const bool IncludeTotalCountAllowed = true;
    private const int LogEventId = LogEvents.ListLabels;
    internal const int MaximumAllowedCount = 100;

    public async Task<Result<ListLabelsResult>> Handle(ListLabelsRequest request, CancellationToken cancellationToken)
    {
        var pagination = request.Pagination.Sanitize(settings: GetRequestSanitizationSettings());

        var query = _dbContext.Labels.WhereNotDeleted().ApplyFilter(filter: request.Filter).OrderBy(orderingMethod: request.OrderingMethod).SelectToModel();
        return await query.ToListResultAsync<LabelModel, ListLabelsResult>(pagination: pagination, cancellationToken: cancellationToken);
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
