using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Domain.Roles;

namespace Desic.Application.Authorization;

public static class AdministratorQueries
{
    // the users who can actually act as an administrator: deleted users and roles that were taken away are left out,
    // and disabled users or users without a linked login can't sign in
    public static IQueryable<Guid> QueryAdministratorUserIds(this IApplicationDbContext dbContext)
        => from userRole in dbContext.UserRoles.WhereNotDeleted()
           join user in dbContext.Users.WhereNotDeleted() on userRole.UserId equals user.Id
           where userRole.RoleId == SystemRoles.Administrator.Id && user.IsActive && dbContext.UserIdentities.Any(x => x.UserId == user.Id)
           select user.Id;
}
