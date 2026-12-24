using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using Desic.Domain.Users;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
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

        // the filter shows who has which role, like the access of a user; checked after WithDeleted, which logs everyone who asks for deleted users
        if (request.Filter.Role != null && !request.CurrentUser.HasPermission(Permissions.Users.ManageAccess)) return new PermissionRequiredError($"This requires the permission '{Permissions.Users.ManageAccess}'");

        var pagination = request.Pagination.Sanitize(settings: GetRequestSanitizationSettings());

        var people = _dbContext.People.IgnoreSoftDeleteFilter(); // a user and their person are always deleted together
        var filtered = users.Value.ApplyFilter(filter: request.Filter);
        if (request.Filter.Role != null) filtered = await WhereHasRole(filtered, request.Filter.Role, cancellationToken);
        var query = filtered.OrderBy(orderingMethod: request.OrderingMethod).SelectToView(people: people);
        return await query.ToListResultAsync<UserView, ListUsersResult>(pagination: pagination, cancellationToken: cancellationToken);
    }

    // written for speed with many users, whether few or nearly all of them have the role:
    // the id is looked up first and is a constant, so that SQL Server makes a plan per role (there are few) and not one for the role that was asked for first
    // Contains and not Any, because Sqlite otherwise goes through all users until it has found a page of them
    private async Task<IQueryable<User>> WhereHasRole(IQueryable<User> users, string name, CancellationToken cancellationToken)
    {
        var roleId = await _dbContext.Roles.Where(x => x.Name == name).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(cancellationToken) ?? Guid.Empty; // nobody has a role that doesn't exist
        return users.Where(u => _dbContext.UserRoles.Where(x => x.RoleId == EF.Constant(roleId)).Select(x => x.UserId).Contains(u.Id));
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
