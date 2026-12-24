using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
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

        // unlike usernames, the names of soft deleted roles can be used again
        var name = request.Model.Name;
        if (await _dbContext.Roles.AnyAsync(x => x.Name == name, cancellationToken)) return RoleErrors.NameExists(name);

        var role = new Role { Id = _dbContext.CreateSequentialGuid(), Name = name };
        _dbContext.Roles.Add(role);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintException)
        {
            // a concurrent request created a role with the same name after the check above (the only unique constraint other than the generated id)
            return RoleErrors.NameExists(name);
        }

        _logger.LogInformation(LogEventId, "Role {RoleId} created", role.Id);

        return new CreateRoleResult { Id = role.Id, Model = request.ReturnRepresentation ? new RoleModel(role, permissions: []) : null, Version = role.Version };
    }
}
