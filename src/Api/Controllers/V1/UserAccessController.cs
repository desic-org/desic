using Desic.Api.Common;
using Desic.Application.Users.Access;
using Desic.Application.Users.Access.AddPermission;
using Desic.Application.Users.Access.AddRole;
using Desic.Application.Users.Access.Get;
using Desic.Application.Users.Access.RemovePermission;
using Desic.Application.Users.Access.RemoveRole;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using DispatchR;
using Microsoft.AspNetCore.Mvc;

namespace Desic.Api.Controllers.V1;

// the roles and direct permissions of a user
[Route("v1/users/{id}")]
public class UserAccessController(IMediator mediator, CurrentUserAccessor currentUserAccessor) : ApiControllerBase
{
    private readonly IMediator _mediator = mediator;
    private readonly CurrentUserAccessor _currentUserAccessor = currentUserAccessor;

    private CurrentUser CurrentUser => _currentUserAccessor.User!; // set because these actions require a registered user

    [HttpGet("access")]
    [RequirePermission(Permissions.Users.ReadAccess)]
    [ProducesResponseType(typeof(UserAccessModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserAccessModel>> Get([FromRoute] Guid id, CancellationToken cancellationToken)
        => ToActionResult(await _mediator.Send(new GetUserAccessRequest { UserId = id }, cancellationToken));

    // the calling user needs to have all permissions of the role (or be an administrator to add another one)
    [HttpPut("roles/{roleId}")]
    [RequirePermission(Permissions.Users.ManageAccess)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> AddRole([FromRoute] Guid id, [FromRoute] Guid roleId, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new AddUserRoleRequest { CurrentUser = CurrentUser, RoleId = roleId, UserId = id }, cancellationToken));

    // the last administrator can't be removed
    [HttpDelete("roles/{roleId}")]
    [RequirePermission(Permissions.Users.ManageAccess)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> RemoveRole([FromRoute] Guid id, [FromRoute] Guid roleId, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new RemoveUserRoleRequest { CurrentUser = CurrentUser, RoleId = roleId, UserId = id }, cancellationToken));

    // the calling user needs to have the permission as well
    [HttpPut("permissions/{permission}")]
    [RequirePermission(Permissions.Users.ManageAccess)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> AddPermission([FromRoute] Guid id, [FromRoute] string permission, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new AddUserPermissionRequest { CurrentUser = CurrentUser, Permission = permission, UserId = id }, cancellationToken));

    [HttpDelete("permissions/{permission}")]
    [RequirePermission(Permissions.Users.ManageAccess)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> RemovePermission([FromRoute] Guid id, [FromRoute] string permission, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new RemoveUserPermissionRequest { Permission = permission, UserId = id }, cancellationToken));
}
