using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.Extensions.Logging;

namespace Desic.Application.IanaTimeZones.List;

public sealed class ListIanaTimeZonesRequestHandler(ILogger<ListIanaTimeZonesRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<ListIanaTimeZonesRequest, Task<Result<ListIanaTimeZonesResult>>>
{
    private readonly ILogger<ListIanaTimeZonesRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;
    internal const bool IncludeTotalCountAllowed = true;
    private const int LogEventId = LogEvents.ListIanaTimeZones;
    internal const int MaximumAllowedCount = 1000; // more than there are, so that a form can get all of them with one request

    public async Task<Result<ListIanaTimeZonesResult>> Handle(ListIanaTimeZonesRequest request, CancellationToken cancellationToken)
    {
        var pagination = request.Pagination.Sanitize(settings: GetRequestSanitizationSettings());

        var query =
            from timeZone in _dbContext.IanaTimeZones.WhereNotDeleted()
            join country in _dbContext.Iso3166Countries.WhereNotDeleted() on timeZone.CountryId equals country.Id into countries
            from country in countries.DefaultIfEmpty() // UTC has no country
            orderby timeZone.Name // unique, so no time zone is repeated or missing between pages
            select new IanaTimeZoneView
            {
                Name = timeZone.Name,
                CountryAlpha2 = country == null ? null : country.Alpha2,
                CountryName = country == null ? null : country.Name,
                Comments = timeZone.Comments,
            };
        return await query.ToListResultAsync<IanaTimeZoneView, ListIanaTimeZonesResult>(pagination: pagination, cancellationToken: cancellationToken);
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
