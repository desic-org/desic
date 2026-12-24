using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Roles;
using Desic.Domain.Authorization;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;

namespace Desic.Application.Users.Access.Get;

public sealed class GetUserAccessRequestHandler(IApplicationDbContext dbContext) : IRequestHandler<GetUserAccessRequest, Task<Result<UserAccessModel>>>
{
    private readonly IApplicationDbContext _dbContext = dbContext;

    public async Task<Result<UserAccessModel>> Handle(GetUserAccessRequest request, CancellationToken cancellationToken)
    {
        var username = await _dbContext.Users.Where(x => x.Id == request.UserId).Select(x => x.Username).FirstOrDefaultAsync(cancellationToken);
        if (username == null) return UserErrors.NotFound(request.UserId);

        var roles = await (
            from userRole in _dbContext.UserRoles
            join role in _dbContext.Roles on userRole.RoleId equals role.Id
            where userRole.UserId == request.UserId
            orderby role.Name
            select new { role.Id, role.Name }).ToListAsync(cancellationToken);
        var rolePermissions = await _dbContext.GetRolePermissionsAsync([.. roles.Select(x => x.Id)], cancellationToken);
        var direct = await _dbContext.UserPermissions.Where(x => x.UserId == request.UserId).Select(x => x.Permission).ToListAsync(cancellationToken);
        direct.RemoveAll(x => !Permissions.All.Contains(x)); // ignores permissions that no longer exist

        return new UserAccessModel
        {
            DirectPermissions = Sort(direct),
            Permissions = Sort(rolePermissions.SelectMany(x => x).Union(direct)),
            Roles = [.. roles.Select(x => new UserAccessRoleModel { Id = x.Id, Name = x.Name, Permissions = Sort(rolePermissions[x.Id]) })],
            Username = username,
        };
    }

    private static List<string> Sort(IEnumerable<string> permissions) => [.. permissions.Order(StringComparer.Ordinal)];
}
