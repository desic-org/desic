using Desic.Api.Common;
using Desic.Application.SystemStatuses;
using Desic.Application.SystemStatuses.Get;
using Desic.Application.SystemStatuses.Update;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace Desic.Api.Controllers.V1;

// whether the system is read-only or down; each action that has to work while it is down states that itself
[Description("Whether the system works as usual, is read-only, or is down for maintenance. These operations also work while the system is read-only or down.")]
[Route("v1/[controller]")]
public class SystemStatusController(IMediator mediator, CurrentUserAccessor currentUserAccessor) : ApiControllerBase
{
    private readonly IMediator _mediator = mediator;
    private readonly CurrentUserAccessor _currentUserAccessor = currentUserAccessor;

    private CurrentUser CurrentUser => _currentUserAccessor.User!; // set because these actions require a registered user

    /// <summary>Get the mode of the system</summary>
    /// <remarks>
    /// The answer has the mode, and the message that explains it to people. You don't need this before each request: the answer to a request with a valid access token has the mode in the header <c>System-Mode</c>.
    /// </remarks>
    [HttpGet]
    [AllowWhileDown]
    [AnyRegisteredUser]
    [ProducesResponseType(typeof(SystemStatusModel), StatusCodes.Status200OK)]
    public async Task<ActionResult<SystemStatusModel>> Get(CancellationToken cancellationToken)
        => ToActionResult(await _mediator.Send(new GetSystemStatusRequest { CurrentUser = CurrentUser }, cancellationToken));

    /// <summary>Change the mode of the system</summary>
    /// <remarks>
    /// This changes the mode and the message for everyone. It applies right away: after this answer, nothing is saved that the new mode doesn't allow.
    ///
    /// Look at <c>mode</c> in the answer. If <c>minimumMode</c> is stricter than the mode that you sent, yours is saved but doesn't count yet.
    /// </remarks>
    /// <response code="409">Someone else changed the mode at the same moment. You can try again.</response>
    [HttpPut]
    [AllowWhileDown]
    [RequirePermission(Permissions.System.ManageMode)]
    [ProducesResponseType(typeof(SystemStatusModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SystemStatusModel>> Update([FromBody] UpdateSystemStatus status, CancellationToken cancellationToken)
        => ToActionResult(await _mediator.Send(new UpdateSystemStatusRequest { CurrentUser = CurrentUser, Model = status }, cancellationToken));
}
