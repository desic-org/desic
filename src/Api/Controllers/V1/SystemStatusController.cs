using Desic.Api.Common;
using Desic.Application.SystemStatuses;
using Desic.Application.SystemStatuses.Get;
using Desic.Application.SystemStatuses.Update;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using DispatchR;
using Microsoft.AspNetCore.Mvc;

namespace Desic.Api.Controllers.V1;

// whether the system is read-only or down; each action that has to work while it is down states that itself
[Route("v1/[controller]")]
public class SystemStatusController(IMediator mediator, CurrentUserAccessor currentUserAccessor) : ApiControllerBase
{
    private readonly IMediator _mediator = mediator;
    private readonly CurrentUserAccessor _currentUserAccessor = currentUserAccessor;

    private CurrentUser CurrentUser => _currentUserAccessor.User!; // set because these actions require a registered user

    [HttpGet]
    [AllowWhileDown]
    [AnyRegisteredUser]
    [ProducesResponseType(typeof(SystemStatusModel), StatusCodes.Status200OK)]
    public async Task<ActionResult<SystemStatusModel>> Get(CancellationToken cancellationToken)
        => ToActionResult(await _mediator.Send(new GetSystemStatusRequest { CurrentUser = CurrentUser }, cancellationToken));

    [HttpPut]
    [AllowWhileDown]
    [RequirePermission(Permissions.System.ManageMode)]
    [ProducesResponseType(typeof(SystemStatusModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SystemStatusModel>> Update([FromBody] UpdateSystemStatus status, CancellationToken cancellationToken)
        => ToActionResult(await _mediator.Send(new UpdateSystemStatusRequest { CurrentUser = CurrentUser, Model = status }, cancellationToken));
}
