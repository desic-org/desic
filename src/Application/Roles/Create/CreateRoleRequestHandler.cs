using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using DispatchR.Abstractions.Send;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Roles.Create;

public sealed class CreateRoleRequestHandler(ILogger<CreateRoleRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<CreateRoleRequest, Task<Result<CreateRoleResult>>>
{
    private readonly ILogger<CreateRoleRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.CreateRole;

    public async Task<Result<CreateRoleResult>> Handle(CreateRoleRequest request, CancellationToken cancellationToken)
    {
        // the request has already been validated by CreateRoleRequestValidator (run by the ValidationBehavior mediator pipeline)

        var permissions = request.Model.Permissions;
        if (permissions.Count > 0)
        {
            // the user of the request was loaded before its body was read, which can take minutes, so only use this one
            var caller = await _dbContext.ReadAgainAsync(request.CurrentUser, [Permissions.Roles.Manage], cancellationToken);
            if (caller.IsFailure) return caller.Error;

            var cantGrant = caller.Value.CheckCanGrant(permissions);
            if (cantGrant != null) return cantGrant;
        }

        // unlike usernames, the names of soft deleted roles can be used again
        var name = request.Model.Name;
        if (await _dbContext.Roles.WhereNotDeleted().AnyAsync(x => x.Name == name, cancellationToken)) return RoleErrors.NameExists(name);

        var role = new Role { Id = _dbContext.CreateSequentialGuid(), Name = name };
        _dbContext.Roles.Add(role);
        await _dbContext.AddRolePermissionsAsync(role, permissions, cancellationToken); // saved together with the role

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintException)
        {
            // a concurrent request created a role with the same name after the check above (the only unique constraint that a new role can violate, other than its generated id)
            return RoleErrors.NameExists(name);
        }

        _logger.LogInformation(LogEventId, "Role {RoleId} created by user {CurrentUserId}", role.Id, request.CurrentUser.Id);
        foreach (var permission in permissions) _logger.LogInformation(LogEvents.AddRolePermission, "Permission {Permission} added to role {RoleId} by user {CurrentUserId}", permission, role.Id, request.CurrentUser.Id);

        return new CreateRoleResult { Id = role.Id, Model = request.ReturnRepresentation ? new RoleModel(role, permissions) : null, Version = role.Version };
    }
}
