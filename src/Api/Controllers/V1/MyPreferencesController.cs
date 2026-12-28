using Desic.Api.Common;
using Desic.Application.Users.Current;
using Desic.Application.Users.Preferences.Reset;
using Desic.Application.Users.Preferences.UpdateAppearance;
using Desic.Application.Users.Preferences.UpdateList;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace Desic.Api.Controllers.V1;

// how the calling user wants to see the frontend; GET /v1/me returns it
[Description("How you want to see the website that uses this api: its colors, and the columns and page size of its lists. The api only saves this, it doesn't change any answer. "
    + "To see what you chose, use `GET /v1/me`.\n\n"
    + "You can also change your preferences while the system is read-only.")]
[Route("v1/me/preferences")]
public class MyPreferencesController(IMediator mediator, CurrentUserAccessor currentUserAccessor) : ApiControllerBase
{
    private readonly IMediator _mediator = mediator;
    private readonly CurrentUserAccessor _currentUserAccessor = currentUserAccessor;

    private CurrentUser CurrentUser => _currentUserAccessor.User!; // set because these actions require a registered user

    /// <summary>Choose your colors</summary>
    /// <remarks>
    /// This saves the theme and the main color for your own user.
    /// </remarks>
    /// <response code="409">Another request changed your preferences at the same moment. You can try again.</response>
    [HttpPut("appearance")]
    [AnyRegisteredUser]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> UpdateAppearance([FromBody] UpdateUserAppearance appearance, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new UpdateUserAppearanceRequest { CurrentUser = CurrentUser, Model = appearance }, cancellationToken));

    /// <summary>Choose the columns and page size of a list</summary>
    /// <remarks>
    /// This replaces everything that you chose for this list. You can save this for at most 50 lists. For more, the answer is a 400.
    ///
    /// The api doesn't know which lists and columns the website has, so it is not an error if one doesn't exist.
    /// </remarks>
    /// <param name="list">The name of the list, e.g. <c>people</c>: words in lowercase with a hyphen between them, at most 50 characters.</param>
    /// <response code="409">Another request changed your preferences at the same moment. You can try again.</response>
    [HttpPut("lists/{list}")]
    [AnyRegisteredUser]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> UpdateList([FromRoute] string list, [FromBody] UpdateUserListPreference preference, CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new UpdateUserListPreferenceRequest { CurrentUser = CurrentUser, List = list, Model = preference }, cancellationToken));

    /// <summary>Remove all your preferences</summary>
    /// <remarks>
    /// This removes the colors that you chose, and your choices for all lists. You then see the website as someone who never chose anything.
    ///
    /// If you have no preferences, nothing changes and the answer is also a 204.
    /// </remarks>
    /// <response code="409">Another request changed your preferences at the same moment. You can try again.</response>
    [HttpDelete]
    [AnyRegisteredUser]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Reset(CancellationToken cancellationToken)
        => ToNoContentResult(await _mediator.Send(new ResetUserPreferencesRequest { CurrentUser = CurrentUser }, cancellationToken));
}
