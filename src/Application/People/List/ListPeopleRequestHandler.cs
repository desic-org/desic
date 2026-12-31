using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using DispatchR.Abstractions.Send;
using Microsoft.Extensions.Logging;

namespace Desic.Application.People.List;

public sealed class ListPeopleRequestHandler(ILogger<ListPeopleRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<ListPeopleRequest, Task<Result<ListPeopleResult>>>
{
    private readonly ILogger<ListPeopleRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;
    internal const bool IncludeTotalCountAllowed = true;
    private const int LogEventId = LogEvents.ListPeople;
    internal const int MaximumAllowedCount = 100;

    public async Task<Result<ListPeopleResult>> Handle(ListPeopleRequest request, CancellationToken cancellationToken)
    {
        var people = _dbContext.People.WithDeleted(request.Filter.Deleted, request.CurrentUser, Permissions.People.ReadDeleted, _logger, LogEventId);
        if (people.IsFailure) return people.Error;

        var pagination = request.Pagination.Sanitize(settings: GetRequestSanitizationSettings());

        var users = _dbContext.Users.IncludingDeletedUnchecked(); // a person and their user are always deleted together
        var query = people.Value.ApplyFilter(filter: request.Filter, users: users).OrderBy(orderingMethod: request.OrderingMethod).SelectToView(users: users);
        return await query.ToListResultAsync<PersonView, ListPeopleResult>(pagination: pagination, cancellationToken: cancellationToken);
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
