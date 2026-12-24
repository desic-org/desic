using Desic.Api.Common;
using Desic.Api.Dtos;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Roles;
using Desic.Application.Roles.AddPermission;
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

[Route("v1/[controller]")]
public class RolesController(ILogger<RolesController> logger, IMediator mediator, CurrentUserAccessor currentUserAccessor) : ApiControllerBase
{
    private readonly ILogger<RolesController> _logger = logger;
    private readonly IMediator _mediator = mediator;
    private readonly CurrentUserAccessor _currentUserAccessor = currentUserAccessor;

    private CurrentUser CurrentUser => _currentUserAccessor.User!; // set because the actions require a registered user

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

    [HttpPost]
    [RequirePermission(Permissions.Roles.Manage)]
    [ReturnsETag]
    [ProducesResponseType(typeof(RoleModel), StatusCodes.Status201Created)] // body only with "Prefer: return=representation"
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoleModel>> Create([FromBody] CreateRole role, [FromHeader(Name = Headers.Keys.Prefer)] string? preferHeaderValue, CancellationToken cancellationToken)
    {
        var request = new CreateRoleRequest { Model = role, ReturnRepresentation = Headers.Values.IsPreferRepresentation(preferHeaderValue) };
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
    // the permissions have their own endpoints and aren't covered by the version, but they are in the response, so reading roles is needed too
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
    [HttpDelete("{id}")]
    [RequirePermission(Permissions.Roles.Manage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete([FromRoute] Guid id, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new DeleteRoleRequest { Id = id }, cancellationToken));

    // the calling user needs to have the permission as well
    [HttpPut("{id}/permissions/{permission}")]
    [RequirePermission(Permissions.Roles.Manage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> AddPermission([FromRoute] Guid id, [FromRoute] string permission, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new AddRolePermissionRequest { CurrentUser = CurrentUser, Permission = permission, RoleId = id }, cancellationToken));

    [HttpDelete("{id}/permissions/{permission}")]
    [RequirePermission(Permissions.Roles.Manage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> RemovePermission([FromRoute] Guid id, [FromRoute] string permission, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new RemoveRolePermissionRequest { Permission = permission, RoleId = id }, cancellationToken));
}
