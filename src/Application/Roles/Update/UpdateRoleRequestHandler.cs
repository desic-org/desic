using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Roles.Update;

public sealed class UpdateRoleRequestHandler(ILogger<UpdateRoleRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<UpdateRoleRequest, Task<Result<RoleModel>>>
{
    private readonly ILogger<UpdateRoleRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.UpdateRole;

    public async Task<Result<RoleModel>> Handle(UpdateRoleRequest request, CancellationToken cancellationToken)
    {
        // tracked, so that only the values that actually change are saved (queries don't track by default)
        var role = await _dbContext.Roles.WhereNotDeleted().AsTracking().GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (role == null) return RoleErrors.NotFound(request.Id);

        var cantChange = role.CheckCanChange();
        if (cantChange != null) return cantChange;

        var permissions = (await _dbContext.GetRolePermissionsAsync([role.Id], cancellationToken))[role.Id];
        var cantRename = request.CurrentUser.CheckCanRenameRole(permissions);
        if (cantRename != null) return cantRename;

        if (role.Version != request.Version) return new VersionMismatchError();

        // unlike usernames, the names of soft deleted roles can be used again
        var name = request.Model.Name;
        if (await _dbContext.Roles.WhereNotDeleted().AnyAsync(x => x.Name == name && x.Id != role.Id, cancellationToken)) return RoleErrors.NameExists(name);

        var previousName = role.Name;
        role.Name = name;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken); // also sets the modified audit values and the new version (see AuditingInterceptor in Infrastructure)
        }
        catch (DbUpdateConcurrencyException)
        {
            // a concurrent request changed or deleted the role after it was loaded above
            return new VersionMismatchError();
        }
        catch (UniqueConstraintException)
        {
            // a concurrent request used the name after the check above (the only unique constraint other than the generated id)
            return RoleErrors.NameExists(name);
        }

        if (name != previousName) _logger.LogInformation(LogEventId, "Role {RoleId} renamed from '{PreviousName}' to '{Name}' by user {CurrentUserId}", role.Id, previousName, name, request.CurrentUser.Id);

        return new RoleModel(role, permissions);
    }
}
