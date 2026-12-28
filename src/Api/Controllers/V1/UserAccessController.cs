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
using System.ComponentModel;

namespace Desic.Api.Controllers.V1;

// the roles and direct permissions of a user
[Description("What a user can do: their roles, and the permissions that they have directly. A user has the permissions of all their roles and the direct ones together. "
    + "A change applies from the next request of the user.\n\n"
    + "To see your own access, use `GET /v1/me/access`.")]
[Route("v1/users/{id}")]
public class UserAccessController(IMediator mediator, CurrentUserAccessor currentUserAccessor) : ApiControllerBase
{
    private readonly IMediator _mediator = mediator;
    private readonly CurrentUserAccessor _currentUserAccessor = currentUserAccessor;

    private CurrentUser CurrentUser => _currentUserAccessor.User!; // set because these actions require a registered user

    /// <summary>Get the access of a user</summary>
    /// <remarks>
    /// The answer has the roles and permissions of the user, and shows where each permission comes from. A disabled user can't use the api, but the answer still shows the access that they get back when someone enables them.
    /// </remarks>
    /// <param name="id">The id of the user.</param>
    /// <response code="404">There is no user with this id, or it is deleted.</response>
    [HttpGet("access")]
    [RequirePermission(Permissions.Users.ReadAccess)]
    [ProducesResponseType(typeof(UserAccessModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserAccessModel>> Get([FromRoute] Guid id, CancellationToken cancellationToken)
        => ToActionResult(await _mediator.Send(new GetUserAccessRequest { UserId = id }, cancellationToken));

    /// <summary>Give a role to a user</summary>
    /// <remarks>
    /// You can only give a role if you have all of its permissions yourself. Only an administrator can give the role Administrator. Otherwise the answer is a 403, even if the user already has the role.
    ///
    /// If the user already has the role, nothing changes and the answer is also a 204.
    /// </remarks>
    /// <param name="id">The id of the user.</param>
    /// <param name="roleId">The id of the role. Use <c>GET /v1/roles</c> to find it.</param>
    /// <response code="404">There is no user or no role with this id, or it is deleted. <c>detail</c> says which of the two it is.</response>
    // the calling user needs to have all permissions of the role (or be an administrator to add another one)
    [HttpPut("roles/{roleId}")]
    [RequirePermission(Permissions.Users.ManageAccess)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> AddRole([FromRoute] Guid id, [FromRoute] Guid roleId, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new AddUserRoleRequest { CurrentUser = CurrentUser, RoleId = roleId, UserId = id }, cancellationToken));

    /// <summary>Take a role away from a user</summary>
    /// <remarks>
    /// The user keeps a permission of this role if they also have it directly or from another role. You don't need to have the permissions of the role yourself. But only an administrator can take away the role Administrator. Otherwise the answer is a 403, even if the user doesn't have that role.
    ///
    /// In all other cases, if the user doesn't have the role, or there is no role with this id, nothing changes and the answer is also a 204.
    /// </remarks>
    /// <param name="id">The id of the user.</param>
    /// <param name="roleId">The id of the role.</param>
    /// <response code="404">There is no user with this id, or it is deleted.</response>
    /// <response code="409">You can't take away the role Administrator if there is no other administrator who can sign in.</response>
    // the last administrator can't be removed
    [HttpDelete("roles/{roleId}")]
    [RequirePermission(Permissions.Users.ManageAccess)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> RemoveRole([FromRoute] Guid id, [FromRoute] Guid roleId, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new RemoveUserRoleRequest { CurrentUser = CurrentUser, RoleId = roleId, UserId = id }, cancellationToken));

    /// <summary>Give a permission to a user</summary>
    /// <remarks>
    /// This gives the permission directly, without a role. You can only give a permission that you have yourself. Otherwise the answer is a 403, even if the user already has it.
    ///
    /// If the user already has the permission directly, nothing changes and the answer is also a 204.
    /// </remarks>
    /// <param name="id">The id of the user.</param>
    /// <param name="permission">The key of the permission, e.g. <c>users.read</c>. Use <c>GET /v1/permissions</c> to see all keys.</param>
    /// <response code="404">There is no user with this id, the user is deleted, or there is no permission with this key. <c>detail</c> says whether it is the user or the permission.</response>
    // the calling user needs to have the permission as well
    [HttpPut("permissions/{permission}")]
    [RequirePermission(Permissions.Users.ManageAccess)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> AddPermission([FromRoute] Guid id, [FromRoute] string permission, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new AddUserPermissionRequest { CurrentUser = CurrentUser, Permission = permission, UserId = id }, cancellationToken));

    /// <summary>Take a permission away from a user</summary>
    /// <remarks>
    /// This only takes away a permission that the user has directly. If they also have it from a role, they keep it. You don't need to have the permission yourself.
    ///
    /// If the user doesn't have the permission directly, or there is no permission with this key, nothing changes and the answer is also a 204.
    /// </remarks>
    /// <param name="id">The id of the user.</param>
    /// <param name="permission">The key of the permission, e.g. <c>users.read</c>.</param>
    /// <response code="404">There is no user with this id, or it is deleted.</response>
    [HttpDelete("permissions/{permission}")]
    [RequirePermission(Permissions.Users.ManageAccess)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> RemovePermission([FromRoute] Guid id, [FromRoute] string permission, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new RemoveUserPermissionRequest { Permission = permission, UserId = id }, cancellationToken));
}
