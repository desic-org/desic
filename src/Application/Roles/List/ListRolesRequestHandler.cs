using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using DispatchR.Abstractions.Send;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Roles.List;

public sealed class ListRolesRequestHandler(ILogger<ListRolesRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<ListRolesRequest, Task<Result<ListRolesResult>>>
{
    private readonly ILogger<ListRolesRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;
    internal const bool IncludeTotalCountAllowed = true;
    private const int LogEventId = LogEvents.ListRoles;
    internal const int MaximumAllowedCount = 100;

    public async Task<Result<ListRolesResult>> Handle(ListRolesRequest request, CancellationToken cancellationToken)
    {
        var roles = _dbContext.Roles.WithDeleted(request.Filter.Deleted, request.CurrentUser, Permissions.Roles.ReadDeleted, _logger, LogEventId);
        if (roles.IsFailure) return roles.Error;

        var pagination = request.Pagination.Sanitize(settings: GetRequestSanitizationSettings());

        var query = roles.Value.ApplyFilter(filter: request.Filter).OrderBy(orderingMethod: request.OrderingMethod, filter: request.Filter).SelectToView();
        return await query.ToListResultAsync<RoleView, ListRolesResult>(pagination: pagination, cancellationToken: cancellationToken);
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
