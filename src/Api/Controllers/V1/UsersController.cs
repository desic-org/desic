using Desic.Api.Common;
using Desic.Api.Dtos;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Users;
using Desic.Application.Users.Create;
using Desic.Application.Users.Current;
using Desic.Application.Users.Delete;
using Desic.Application.Users.Disable;
using Desic.Application.Users.Enable;
using Desic.Application.Users.Get;
using Desic.Application.Users.List;
using Desic.Application.Users.Update;
using Desic.Domain.Authorization;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace Desic.Api.Controllers.V1;

[Route("v1/[controller]")]
public class UsersController(ILogger<UsersController> logger, IMediator mediator, CurrentUserAccessor currentUserAccessor) : ApiControllerBase
{
    private readonly ILogger<UsersController> _logger = logger;
    private readonly IMediator _mediator = mediator;
    private readonly CurrentUserAccessor _currentUserAccessor = currentUserAccessor;

    private CurrentUser CurrentUser => _currentUserAccessor.User!; // set because the actions require a registered user

    // without ETags, since those are for a single user: retrieve the user before changing it
    [HttpGet]
    [RequirePermission(Permissions.Users.Read)]
    [ProducesResponseType(typeof(ListUsersResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ListUsersResult>> List([FromQuery] Pagination pagination, [FromQuery] UsersFilter filter, [FromQuery] OrderingMethodFromQuery<UsersOrderingProperty> orderingMethodFromQuery, CancellationToken cancellationToken)
    {
        var orderingMethod = ConvertOrderingMethod(orderingMethodFromQuery, out var problemResult, _logger, LogEvents.ListUsers);
        if (orderingMethod == null) return problemResult!;

        var request = new ListUsersRequest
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
    [RequirePermission(Permissions.Users.Read)]
    [ReturnsETag]
    [ProducesResponseType(typeof(UserModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserModel>> Get([FromRoute] Guid id, [FromQuery(Name = nameof(SoftDeletableFilter.Deleted)), DefaultValue(DeletedItems.Exclude), Description(DeletedDescription)] DeletedItems deleted, CancellationToken cancellationToken)
    {
        // attaches the user id to every log written while handling the request (including the handler's)
        using var loggerScope = _logger.BeginScope("UserId:{UserId}", id);

        var request = new GetUserByIdRequest { CurrentUser = CurrentUser, Deleted = deleted, Id = id };
        var result = await _mediator.Send(request, cancellationToken);
        if (result.IsSuccess) HttpContext.AddResponseHeaderETag(result.Value.Version);

        return ToActionResult(result);
    }

    [HttpPost]
    [RequirePermission(Permissions.Users.Create)]
    [ReturnsETag]
    [ProducesResponseType(typeof(UserModel), StatusCodes.Status201Created)] // body only with "Prefer: return=representation"
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserModel>> Create([FromBody] CreateUser user, [FromHeader(Name = Headers.Keys.Prefer)] string? preferHeaderValue, CancellationToken cancellationToken)
    {
        var request = new CreateUserRequest { Model = user, ReturnRepresentation = Headers.Values.IsPreferRepresentation(preferHeaderValue) };
        var resultCreate = await _mediator.Send(request, cancellationToken);
        if (resultCreate.IsFailure) return Problem(resultCreate.Error);
        var value = resultCreate.Value;
        _logger.LogDebug(LogEvents.CreateUser, "Adding {HeaderName} response header with value {EntityId}", Headers.Keys.EntityId, value.Id);
        HttpContext.AddResponseHeaderEntityId(value.Id);
        HttpContext.AddResponseHeaderETag(value.Version);
        // 201 with a path-only (relative) Location (e.g. /v1/users/{id}), resolved by the client against the request uri, so the api
        // never needs to know its public scheme/host (which differ behind tls terminating proxies, ingresses and gateways);
        // the body is only included when requested ("Prefer: return=representation"), otherwise it is empty
        var location = Url.Action(nameof(Get), new { id = value.Id });
        return Created(location, value.Model);
    }

    // replaces the values that can be edited; the response is the updated user with its new ETag, so clients can continue editing without retrieving it again
    // (strictly, RFC 9110 only allows an ETag in the response to a PUT if the request body was stored as is, but clients can't assume that here since the body is not a complete user)
    [HttpPut("{id}")]
    [RequirePermission(Permissions.Users.Update)]
    [ReturnsETag]
    [ProducesResponseType(typeof(UserModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult<UserModel>> Update([FromRoute] Guid id, [FromBody] UpdateUser user, [FromHeader(Name = Headers.Keys.IfMatch)] string? ifMatchHeaderValue, CancellationToken cancellationToken)
    {
        if (!TryReadIfMatch(ifMatchHeaderValue, out var version, out var problemResult)) return problemResult;

        var result = await _mediator.Send(new UpdateUserRequest { CurrentUser = CurrentUser, Id = id, Model = user, Version = version }, cancellationToken);
        if (result.IsSuccess) HttpContext.AddResponseHeaderETag(result.Value.Version);

        return ToActionResult(result);
    }

    // permanent (disable the user instead if they may need access again): the username remains reserved and the user's login can't be registered again; the user's person and its contact details are deleted too
    [HttpDelete("{id}")]
    [RequirePermission(Permissions.Users.Delete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete([FromRoute] Guid id, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new DeleteUserRequest { CurrentUser = CurrentUser, Id = id }, cancellationToken));

    // takes effect with the user's next request; If-Match is not needed, since the result doesn't depend on the user's other values
    [HttpPut("{id}/disabled")]
    [RequirePermission(Permissions.Users.Disable)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Disable([FromRoute] Guid id, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new DisableUserRequest { CurrentUser = CurrentUser, Id = id }, cancellationToken));

    // gives the user the same access as before
    [HttpDelete("{id}/disabled")]
    [RequirePermission(Permissions.Users.Disable)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Enable([FromRoute] Guid id, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new EnableUserRequest { CurrentUser = CurrentUser, Id = id }, cancellationToken));
}
