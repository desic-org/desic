using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using DispatchR.Abstractions.Send;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.List;

public sealed class ListUsersRequestHandler(ILogger<ListUsersRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<ListUsersRequest, Task<Result<ListUsersResult>>>
{
    private readonly ILogger<ListUsersRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;
    internal const bool IncludeTotalCountAllowed = true;
    private const int LogEventId = LogEvents.ListUsers;
    internal const int MaximumAllowedCount = 100;

    public async Task<Result<ListUsersResult>> Handle(ListUsersRequest request, CancellationToken cancellationToken)
    {
        var users = _dbContext.Users.WithDeleted(request.Filter.Deleted, request.CurrentUser, Permissions.Users.ReadDeleted, _logger, LogEventId);
        if (users.IsFailure) return users.Error;

        var pagination = request.Pagination.Sanitize(settings: GetRequestSanitizationSettings());

        var people = _dbContext.People.IgnoreSoftDeleteFilter(); // a user and their person are always deleted together
        var query = users.Value.ApplyFilter(filter: request.Filter).OrderBy(orderingMethod: request.OrderingMethod).SelectToView(people: people);
        return await query.ToListResultAsync<UserView, ListUsersResult>(pagination: pagination, cancellationToken: cancellationToken);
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
