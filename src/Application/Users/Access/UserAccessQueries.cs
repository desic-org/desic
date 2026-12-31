using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Roles;
using Desic.Domain.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text.Json;

namespace Desic.Application.Users.Access;

internal static class UserAccessQueries
{
    // null: there is no such user, or it is deleted
    internal static async Task<UserAccessModel?> GetUserAccessAsync(this IApplicationDbContext dbContext, Guid userId, CancellationToken cancellationToken)
    {
        // how many the user ever had, including the ones that were removed: these records are never erased, so with this the version also changes when something is given and taken away again
        // read first, so that a change while the rest is read can only result in a version that never matches; deleted ones are only included to count
        var roleCount = await dbContext.UserRoles.IncludingDeletedUnchecked().CountAsync(x => x.UserId == userId, cancellationToken);
        var permissionCount = await dbContext.UserPermissions.IncludingDeletedUnchecked().CountAsync(x => x.UserId == userId, cancellationToken);

        var username = await dbContext.Users.WhereNotDeleted().Where(x => x.Id == userId).Select(x => x.Username).FirstOrDefaultAsync(cancellationToken);
        if (username == null) return null;

        var roles = await (
            from userRole in dbContext.UserRoles.WhereNotDeleted()
            join role in dbContext.Roles.WhereNotDeleted() on userRole.RoleId equals role.Id
            where userRole.UserId == userId
            orderby role.Name
            select new { role.Id, role.Name, role.Version }).ToListAsync(cancellationToken);
        var rolePermissions = await dbContext.GetRolePermissionsAsync([.. roles.Select(x => x.Id)], cancellationToken);
        var direct = await dbContext.UserPermissions.WhereNotDeleted().Where(x => x.UserId == userId).Select(x => x.Permission).ToListAsync(cancellationToken);
        direct.RemoveAll(x => !Permissions.All.Contains(x)); // ignores permissions that no longer exist

        var result = new UserAccessModel
        {
            DirectPermissions = Sort(direct),
            Permissions = Sort(rolePermissions.SelectMany(x => x).Union(direct)),
            Roles = [.. roles.Select(x => new UserAccessRoleModel { Id = x.Id, Name = x.Name, Permissions = Sort(rolePermissions[x.Id]) })],
            Username = username,
        };
        result.Version = GetVersion(result, roles.Select(x => x.Version), roleCount, permissionCount);
        return result;
    }

    // of everything that the caller sees, since the access of a user has no record of its own; not the version of the user, which also someone without the permission to see access gets
    // everything in it has a fixed order, otherwise the same access would have several versions
    private static Guid GetVersion(UserAccessModel model, IEnumerable<Guid> roleVersions, int roleCount, int permissionCount)
    {
        var hash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { model, roleVersions, roleCount, permissionCount }));
        return new Guid(hash.AsSpan(0, 16));
    }

    private static List<string> Sort(IEnumerable<string> permissions) => [.. permissions.Order(StringComparer.Ordinal)];
}
