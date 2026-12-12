using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Users.Current;

public sealed class GetCurrentUserRequestHandler(ILogger<GetCurrentUserRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<GetCurrentUserRequest, Task<Result<CurrentUser>>>
{
    private readonly ILogger<GetCurrentUserRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.GetCurrentUser;

    public async Task<Result<CurrentUser>> Handle(GetCurrentUserRequest request, CancellationToken cancellationToken)
    {
        // runs for every authenticated request; not cached so that disabling or deleting a user, or changing their permissions, takes effect immediately
        // soft deleted users are included to tell them apart from logins that aren't registered
        var user = await (
            from identity in _dbContext.UserIdentities
            join u in _dbContext.Users on identity.UserId equals u.Id
            where identity.Issuer == request.Identity.Issuer && identity.Subject == request.Identity.Subject
            select new { u.Id, u.Username, u.IsActive, u.DeletedOn, u.PersonId, LoginId = identity.Id, identity.ProfileHash, identity.ProfileTokenIssuedOn })
            .IgnoreSoftDeleteFilter()
            .SingleOrDefaultAsync(cancellationToken);

        if (user == null)
        {
            _logger.LogDebug(LogEventId, "The login is not registered");
            return new UserNotRegisteredError();
        }

        if (!user.IsActive || user.DeletedOn != null)
        {
            _logger.LogInformation(LogEventId, "Access denied for disabled or deleted user {UserId}", user.Id);
            return new UserNotActiveError();
        }

        var (permissions, isAdministrator) = await GetPermissions(user.Id, cancellationToken);
        return new CurrentUser(Id: user.Id, Username: user.Username, Permissions: permissions)
        {
            IsAdministrator = isAdministrator,
            PersonId = user.PersonId,
            LoginId = user.LoginId,
            LoginProfileHash = user.ProfileHash,
            LoginProfileTokenIssuedOn = user.ProfileTokenIssuedOn,
        };
    }

    // never use IgnoreSoftDeleteFilter here (so this can't be combined with the query above): soft deleted records must not grant anything
    private async Task<(IReadOnlySet<string> Permissions, bool IsAdministrator)> GetPermissions(Guid userId, CancellationToken cancellationToken)
    {
        // Roles is joined to exclude soft deleted roles
        var fromRoles =
            from userRole in _dbContext.UserRoles
            join role in _dbContext.Roles on userRole.RoleId equals role.Id
            join rolePermission in _dbContext.RolePermissions on role.Id equals rolePermission.RoleId into rolePermissions
            from rolePermission in rolePermissions.DefaultIfEmpty() // the administrator role has no permission records
            where userRole.UserId == userId
            select new { RoleId = (Guid?)role.Id, Permission = rolePermission == null ? null : rolePermission.Permission };
        var direct =
            from userPermission in _dbContext.UserPermissions
            where userPermission.UserId == userId
            select new { RoleId = (Guid?)null, Permission = (string?)userPermission.Permission };
        var granted = await fromRoles.Concat(direct).ToListAsync(cancellationToken);

        if (granted.Any(x => x.RoleId == SystemRoles.Administrator.Id)) return (Permissions.All, true);
        return (granted.Select(x => x.Permission).OfType<string>().Where(Permissions.All.Contains).ToHashSet(StringComparer.Ordinal), false); // ignores permissions that no longer exist
    }
}
