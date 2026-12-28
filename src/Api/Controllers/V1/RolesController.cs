using Desic.Api.Common;
using Desic.Api.Dtos;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Roles;
using Desic.Application.Roles.AddPermission;
using Desic.Application.Roles.ChangePermissions;
using Desic.Application.Roles.Create;
using Desic.Application.Roles.Delete;
using Desic.Application.Roles.Get;
using Desic.Application.Roles.List;
using Desic.Application.Roles.RemovePermission;
using Desic.Application.Roles.Update;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace Desic.Api.Controllers.V1;

[Description("A role is a group of permissions with a name. A user can have more than one role, and gets the permissions of all of them. "
    + "To give a role to a user, use `PUT /v1/users/{id}/roles/{roleId}`.\n\n"
    + "The role Administrator is a system role: it always has all permissions, also new ones, and nobody can change or delete it.")]
[Route("v1/[controller]")]
public class RolesController(ILogger<RolesController> logger, IMediator mediator, CurrentUserAccessor currentUserAccessor) : ApiControllerBase
{
    private readonly ILogger<RolesController> _logger = logger;
    private readonly IMediator _mediator = mediator;
    private readonly CurrentUserAccessor _currentUserAccessor = currentUserAccessor;

    private CurrentUser CurrentUser => _currentUserAccessor.User!; // set because the actions require a registered user

    /// <summary>List roles</summary>
    /// <remarks>
    /// The roles in the list don't show their permissions. Use <c>GET /v1/roles/{id}</c> to see them.
    ///
    /// The list is in order of name, unless you choose another order with <c>OrderBy</c>. The maximum <c>Count</c> is 100.
    ///
    /// <c>Deleted=Include</c> and <c>Deleted=Only</c> also need the permission <c>roles.read-deleted</c>.
    /// </remarks>
    [HttpGet]
    [RequirePermission(Permissions.Roles.Read)]
    [ProducesResponseType(typeof(ListRolesResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ListRolesResult>> List([FromQuery] Pagination pagination, [FromQuery] RolesFilter filter, [FromQuery] OrderingMethodFromQuery<RolesOrderingProperty> orderingMethodFromQuery, CancellationToken cancellationToken)
    {
        var orderingMethod = ConvertOrderingMethod(orderingMethodFromQuery, out var problemResult, _logger, LogEvents.ListRoles);
        if (orderingMethod == null) return problemResult!;

        var request = new ListRolesRequest
        {
            CurrentUser = CurrentUser,
            Pagination = pagination,
            OrderingMethod = orderingMethod,
            Filter = filter,
        };
        var result = await _mediator.Send(request, cancellationToken);

        return ToActionResult(result);
    }

    /// <summary>Get a role</summary>
    /// <remarks>
    /// The answer has the role and its permissions. A deleted role shows the permissions that it had, but users no longer get these from it.
    ///
    /// To rename the role, or to change several of its permissions at once with <c>POST /v1/roles/{id}/permissions/changes</c>, you need the <c>ETag</c> of this answer. The <c>ETag</c> and <c>modified</c> also change when a permission is added or removed.
    ///
    /// <c>Deleted=Include</c> and <c>Deleted=Only</c> also need the permission <c>roles.read-deleted</c>.
    /// </remarks>
    /// <param name="id">The id of the role.</param>
    /// <response code="404">There is no role with this id, or <c>Deleted</c> leaves it out.</response>
    [HttpGet("{id}")]
    [RequirePermission(Permissions.Roles.Read)]
    [ReturnsETag]
    [ProducesResponseType(typeof(RoleModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RoleModel>> Get([FromRoute] Guid id, [FromQuery(Name = nameof(SoftDeletableFilter.Deleted)), DefaultValue(DeletedItems.Exclude), Description(DeletedDescription)] DeletedItems deleted, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetRoleByIdRequest { CurrentUser = CurrentUser, Deleted = deleted, Id = id }, cancellationToken);
        if (result.IsSuccess) HttpContext.AddResponseHeaderETag(result.Value.Version);

        return ToActionResult(result);
    }

    /// <summary>Create a role</summary>
    /// <remarks>
    /// You can only give the new role permissions that you have yourself. Otherwise the answer is a 403, and the role isn't created. You can also create a role without permissions and add them later.
    ///
    /// Two roles can't have the same name, and capitals don't make a difference: <c>Support</c> and <c>support</c> are the same. You can use the name of a deleted role again.
    /// </remarks>
    /// <response code="409">Another role already has this name.</response>
    [HttpPost]
    [RequirePermission(Permissions.Roles.Manage)]
    [ReturnsETag]
    [ProducesResponseType(typeof(RoleModel), StatusCodes.Status201Created)] // body only with "Prefer: return=representation"
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoleModel>> Create([FromBody] CreateRole role, [FromHeader(Name = Headers.Keys.Prefer)] string? preferHeaderValue, CancellationToken cancellationToken)
    {
        var request = new CreateRoleRequest { CurrentUser = CurrentUser, Model = role, ReturnRepresentation = Headers.Values.IsPreferRepresentation(preferHeaderValue) };
        var result = await _mediator.Send(request, cancellationToken);
        if (result.IsFailure) return Problem(result.Error);

        var value = result.Value;
        HttpContext.AddResponseHeaderEntityId(value.Id);
        HttpContext.AddResponseHeaderETag(value.Version);
        // path-only (relative) Location, see UsersController.Create
        var location = Url.Action(nameof(Get), new { id = value.Id });
        return Created(location, value.Model);
    }

    // replaces the name; the calling user needs to have all permissions of the role as well
    // the permissions have their own endpoints, but they are in the response, so reading roles is needed too; the version also covers them, so nobody renames a role without knowing what it allows now
    /// <summary>Rename a role</summary>
    /// <remarks>
    /// You can only rename a role if you have all of its permissions yourself. Otherwise the answer is a 403. The permissions of the role stay the same.
    /// </remarks>
    /// <param name="id">The id of the role.</param>
    /// <response code="404">There is no role with this id, or it is deleted.</response>
    /// <response code="409">Another role already has this name, or this is a system role. <c>type</c> says which of the two it is.</response>
    [HttpPut("{id}")]
    [RequirePermission(Permissions.Roles.Manage)]
    [RequirePermission(Permissions.Roles.Read)]
    [ReturnsETag]
    [ProducesResponseType(typeof(RoleModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult<RoleModel>> Update([FromRoute] Guid id, [FromBody] UpdateRole role, [FromHeader(Name = Headers.Keys.IfMatch)] string? ifMatchHeaderValue, CancellationToken cancellationToken)
    {
        if (!TryReadIfMatch(ifMatchHeaderValue, out var version, out var problemResult)) return problemResult;

        var result = await _mediator.Send(new UpdateRoleRequest { CurrentUser = CurrentUser, Id = id, Model = role, Version = version }, cancellationToken);
        if (result.IsSuccess) HttpContext.AddResponseHeaderETag(result.Value.Version);

        return ToActionResult(result);
    }

    // only possible while no user has the role
    /// <summary>Delete a role</summary>
    /// <remarks>
    /// You can only delete a role that no user has. Deleted users don't count. You can't undo this, but you can create a new role with the same name.
    /// </remarks>
    /// <param name="id">The id of the role.</param>
    /// <response code="404">There is no role with this id, or it is already deleted.</response>
    /// <response code="409">A user has this role, it is a system role, or someone changed it at the same moment. <c>type</c> says which of these it is. In the last case you can try again.</response>
    [HttpDelete("{id}")]
    [RequirePermission(Permissions.Roles.Manage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete([FromRoute] Guid id, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new DeleteRoleRequest { CurrentUser = CurrentUser, Id = id }, cancellationToken));

    // both permissions, because the ETag is only of use to someone who sees the permissions of the role; the handler checks them again
    /// <summary>Change the permissions of a role</summary>
    /// <remarks>
    /// This adds and removes several permissions at once. Either all changes are saved, or nothing is. You only send what changes, and you can leave out a list without changes. Every user with this role gets the change from their next request.
    ///
    /// The rules are the same as for a single permission. You can only add a permission that you have yourself. Otherwise the answer is a 403, even if the role already has it. You don't need to have the permissions that you remove.
    ///
    /// If the role already has a permission that you add, or doesn't have one that you remove, that part changes nothing.
    /// </remarks>
    /// <param name="id">The id of the role.</param>
    /// <response code="400">A value is not valid, a permission to add doesn't exist, or the header <c>If-Match</c> is not valid.</response>
    /// <response code="404">There is no role with this id, or it is deleted.</response>
    /// <response code="409">This is a system role.</response>
    /// <response code="412">The role was changed in the meantime, and nothing was saved. Get it again to see what changed.</response>
    [HttpPost("{id}/permissions/changes")]
    [RequirePermission(Permissions.Roles.Manage)]
    [RequirePermission(Permissions.Roles.Read)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult> ChangePermissions([FromRoute] Guid id, [FromBody] ChangeRolePermissions changes, [FromHeader(Name = Headers.Keys.IfMatch)] string? ifMatchHeaderValue, CancellationToken cancellationToken)
    {
        if (!TryReadIfMatch(ifMatchHeaderValue, out var version, out var problemResult)) return problemResult;

        return ToNoContentResult(await _mediator.Send(new ChangeRolePermissionsRequest { CurrentUser = CurrentUser, Model = changes, RoleId = id, Version = version }, cancellationToken));
    }

    // the calling user needs to have the permission as well
    /// <summary>Add a permission to a role</summary>
    /// <remarks>
    /// Every user with this role can use the permission from their next request. You can only add a permission that you have yourself. Otherwise the answer is a 403, even if the role already has it.
    ///
    /// If the role already has the permission, nothing changes and the answer is also a 204.
    /// </remarks>
    /// <param name="id">The id of the role.</param>
    /// <param name="permission">The key of the permission, e.g. <c>users.read</c>. Use <c>GET /v1/permissions</c> to see all keys.</param>
    /// <response code="404">There is no role with this id, it is deleted, or there is no permission with this key. <c>type</c> says whether it is the role or the permission.</response>
    /// <response code="409">This is a system role, or others changed the role at the same moment. <c>type</c> says which of the two it is. In the last case you can try again.</response>
    [HttpPut("{id}/permissions/{permission}")]
    [RequirePermission(Permissions.Roles.Manage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> AddPermission([FromRoute] Guid id, [FromRoute] string permission, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new AddRolePermissionRequest { CurrentUser = CurrentUser, Permission = permission, RoleId = id }, cancellationToken));

    /// <summary>Remove a permission from a role</summary>
    /// <remarks>
    /// Users with this role lose the permission from their next request, unless they also have it directly or from another role. You don't need to have the permission yourself.
    ///
    /// If the role doesn't have the permission, or there is no permission with this key, nothing changes and the answer is also a 204.
    /// </remarks>
    /// <param name="id">The id of the role.</param>
    /// <param name="permission">The key of the permission, e.g. <c>users.read</c>.</param>
    /// <response code="404">There is no role with this id, or it is deleted.</response>
    /// <response code="409">This is a system role, or others changed the role at the same moment. <c>type</c> says which of the two it is. In the last case you can try again.</response>
    [HttpDelete("{id}/permissions/{permission}")]
    [RequirePermission(Permissions.Roles.Manage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> RemovePermission([FromRoute] Guid id, [FromRoute] string permission, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new RemoveRolePermissionRequest { CurrentUser = CurrentUser, Permission = permission, RoleId = id }, cancellationToken));
}
