using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Iso3166Countries.List;

public sealed class ListIso3166CountriesRequestHandler(ILogger<ListIso3166CountriesRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<ListIso3166CountriesRequest, Task<Result<ListIso3166CountriesResult>>>
{
    private readonly ILogger<ListIso3166CountriesRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;
    internal const bool IncludeTotalCountAllowed = true;
    private const int LogEventId = LogEvents.ListIso3166Countries;
    internal const int MaximumAllowedCount = 300;

    public async Task<Result<ListIso3166CountriesResult>> Handle(ListIso3166CountriesRequest request, CancellationToken cancellationToken)
    {
        var pagination = request.Pagination.Sanitize(settings: GetRequestSanitizationSettings());

        var query = _dbContext.Iso3166Countries.WhereNotDeleted().ApplyFilter(filter: request.Filter).OrderBy(orderingMethod: request.OrderingMethod).SelectToView();
        return await query.ToListResultAsync<Iso3166CountryView, ListIso3166CountriesResult>(pagination: pagination, cancellationToken: cancellationToken);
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
