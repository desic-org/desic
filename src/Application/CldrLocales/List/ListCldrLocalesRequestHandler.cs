using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using DispatchR.Abstractions.Send;
using Microsoft.Extensions.Logging;

namespace Desic.Application.CldrLocales.List;

public sealed class ListCldrLocalesRequestHandler(ILogger<ListCldrLocalesRequestHandler> logger, ICldrLocales locales) : IRequestHandler<ListCldrLocalesRequest, Task<Result<ListCldrLocalesResult>>>
{
    private readonly ILogger<ListCldrLocalesRequestHandler> _logger = logger;
    private readonly ICldrLocales _locales = locales;
    internal const bool IncludeTotalCountAllowed = true;
    private const int LogEventId = LogEvents.ListCldrLocales;
    internal const int MaximumAllowedCount = 1000; // more than there are, so that a form can get all of them with one request

    public Task<Result<ListCldrLocalesResult>> Handle(ListCldrLocalesRequest request, CancellationToken cancellationToken)
    {
        var pagination = request.Pagination.Sanitize(settings: GetRequestSanitizationSettings());

        // not from the database, so ToListResultAsync doesn't fit
        var result = new ListCldrLocalesResult
        {
            Items = [.. _locales.Tags.Skip(pagination.StartIndex).Take(pagination.Count).Select(x => new CldrLocaleView { Tag = x })],
            StartIndex = pagination.StartIndex,
            TotalCount = pagination.IncludeTotalCount ? _locales.Tags.Count : null,
        };
        return Task.FromResult(new Result<ListCldrLocalesResult>(result));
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
