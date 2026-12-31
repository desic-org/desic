using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Domain.Users;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Linq.Expressions;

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

        // these filters show who has which role, like the access of a user; checked after WithDeleted, which logs everyone who asks for deleted users
        var (roleName, roleIds) = (request.Filter.Role, request.Filter.RoleId);
        if ((roleName != null || roleIds != null) && !request.CurrentUser.HasPermission(Permissions.Users.ReadAccess)) return new PermissionRequiredError($"This requires the permission '{Permissions.Users.ReadAccess}'");

        var pagination = request.Pagination.Sanitize(settings: GetRequestSanitizationSettings());

        var people = _dbContext.People.IncludingDeletedUnchecked(); // a user and their person are always deleted together
        var filtered = users.Value.ApplyFilter(filter: request.Filter);
        if (roleName != null) filtered = await WhereHasRole(filtered, x => x.Name == roleName, cancellationToken);
        if (roleIds != null) filtered = await WhereHasRole(filtered, x => roleIds.Contains(x.Id), cancellationToken);
        var query = filtered.OrderBy(orderingMethod: request.OrderingMethod).SelectToView(people: people);
        return await query.ToListResultAsync<UserView, ListUsersResult>(pagination: pagination, cancellationToken: cancellationToken);
    }

    // the users who have at least one of the roles; written for speed with many users, whether few or nearly all of them have the role:
    // the ids are looked up first and are constants, so that SQL Server makes a plan per role (there are few) and not one for the role that was asked for first
    // so only the ids of roles that exist may get there, never the ones of the request: SQL Server would make and keep a plan for every id that someone makes up
    // Contains and not Any, because Sqlite otherwise goes through all users until it has found a page of them
    private async Task<IQueryable<User>> WhereHasRole(IQueryable<User> users, Expression<Func<Role, bool>> isRole, CancellationToken cancellationToken)
    {
        var roleIds = await _dbContext.Roles.WhereNotDeleted().Where(isRole).OrderBy(x => x.Id).Select(x => x.Id).ToListAsync(cancellationToken); // in a fixed order, so that the same roles are the same query
        return users.Where(u => _dbContext.UserRoles.WhereNotDeleted().Where(x => EF.Constant(roleIds).Contains(x.RoleId)).Select(x => x.UserId).Contains(u.Id));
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
