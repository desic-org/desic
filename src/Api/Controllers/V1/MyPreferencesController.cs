using Desic.Api.Common;
using Desic.Application.Users.Current;
using Desic.Application.Users.Preferences.Reset;
using Desic.Application.Users.Preferences.UpdateAppearance;
using Desic.Application.Users.Preferences.UpdateList;
using DispatchR;
using Microsoft.AspNetCore.Mvc;

namespace Desic.Api.Controllers.V1;

// how the calling user wants to see the frontend; GET /v1/me returns it
[Route("v1/me/preferences")]
public class MyPreferencesController(IMediator mediator, CurrentUserAccessor currentUserAccessor) : ApiControllerBase
{
    private readonly IMediator _mediator = mediator;
    private readonly CurrentUserAccessor _currentUserAccessor = currentUserAccessor;

    private CurrentUser CurrentUser => _currentUserAccessor.User!; // set because these actions require a registered user

    [HttpPut("appearance")]
    [AnyRegisteredUser]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> UpdateAppearance([FromBody] UpdateUserAppearance appearance, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new UpdateUserAppearanceRequest { CurrentUser = CurrentUser, Model = appearance }, cancellationToken));

    [HttpPut("lists/{list}")]
    [AnyRegisteredUser]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> UpdateList([FromRoute] string list, [FromBody] UpdateUserListPreference preference, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new UpdateUserListPreferenceRequest { CurrentUser = CurrentUser, List = list, Model = preference }, cancellationToken));

    [HttpDelete]
    [AnyRegisteredUser]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Reset(CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new ResetUserPreferencesRequest { CurrentUser = CurrentUser }, cancellationToken));
}
