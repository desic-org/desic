using Desic.Api.Common;
using Desic.Application.People;
using Desic.Application.People.Get;
using Desic.Application.People.Update;
using Desic.Application.People.UpdateContactDetails;
using Desic.Application.Users;
using Desic.Application.Users.Access;
using Desic.Application.Users.Access.Get;
using Desic.Application.Users.Current;
using Desic.Application.Users.Register;
using DispatchR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Desic.Api.Controllers.V1;

// the calling user
[Route("v1/[controller]")]
public class MeController(IMediator mediator, IExternalIdentityReader externalIdentityReader, CurrentUserAccessor currentUserAccessor) : ApiControllerBase
{
    private readonly IMediator _mediator = mediator;
    private readonly IExternalIdentityReader _externalIdentityReader = externalIdentityReader;
    private readonly CurrentUserAccessor _currentUserAccessor = currentUserAccessor;

    private CurrentUser CurrentUser => _currentUserAccessor.User!; // set because the actions that use it require a registered user

    [HttpGet]
    [AnyRegisteredUser]
    [ProducesResponseType(typeof(CurrentUserModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CurrentUserModel>> Get(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetCurrentUserDetailsRequest { CurrentUser = CurrentUser }, cancellationToken);

        return ToActionResult(result);
    }

    // the caller's own roles and permissions, which take a permission to see of someone else; the id only comes from the token's user
    [HttpGet("access")]
    [AnyRegisteredUser]
    [ProducesResponseType(typeof(UserAccessModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserAccessModel>> GetAccess(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetUserAccessRequest { UserId = CurrentUser.Id }, cancellationToken);

        return ToActionResult(result);
    }

    // the caller's own person, with the email addresses and phone numbers; the id only comes from the token's user
    [HttpGet("person")]
    [AnyRegisteredUser]
    [ReturnsETag]
    [ProducesResponseType(typeof(PersonModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PersonModel>> GetPerson(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetPersonByIdRequest { CurrentUser = CurrentUser, Id = CurrentUser.PersonId }, cancellationToken);
        if (result.IsSuccess) HttpContext.AddResponseHeaderETag(result.Value.Version);

        return ToActionResult(result);
    }

    // same rules as PUT /v1/people/{id}: replaces the values that can be edited, the ones from the identity provider can't be changed
    [HttpPut("person")]
    [AnyRegisteredUser]
    [ReturnsETag]
    [ProducesResponseType(typeof(PersonModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult<PersonModel>> UpdatePerson([FromBody] UpdatePerson person, [FromHeader(Name = Headers.Keys.IfMatch)] string? ifMatchHeaderValue, CancellationToken cancellationToken)
    {
        if (!TryReadIfMatch(ifMatchHeaderValue, out var version, out var problemResult)) return problemResult;

        var result = await _mediator.Send(new UpdatePersonRequest { CurrentUser = CurrentUser, Id = CurrentUser.PersonId, Model = person, Version = version }, cancellationToken);
        if (result.IsSuccess) HttpContext.AddResponseHeaderETag(result.Value.Version);

        return ToActionResult(result);
    }

    // same rules as PUT /v1/people/{id}/contact-details
    [HttpPut("person/contact-details")]
    [AnyRegisteredUser]
    [ReturnsETag]
    [ProducesResponseType(typeof(PersonModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult<PersonModel>> UpdateContactDetails([FromBody] UpdateContactDetails contactDetails, [FromHeader(Name = Headers.Keys.IfMatch)] string? ifMatchHeaderValue, CancellationToken cancellationToken)
    {
        if (!TryReadIfMatch(ifMatchHeaderValue, out var version, out var problemResult)) return problemResult;

        var result = await _mediator.Send(new UpdateContactDetailsRequest { CurrentUser = CurrentUser, PersonId = CurrentUser.PersonId, Model = contactDetails, Version = version }, cancellationToken);
        if (result.IsSuccess) HttpContext.AddResponseHeaderETag(result.Value.Version);

        return ToActionResult(result);
    }

    // creates a user for the login identified by the access token
    [HttpPost]
    [Authorize(Policy = AuthenticationExtensions.ValidTokenPolicy)] // the caller isn't registered yet
    [ProducesResponseType(typeof(UserModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserModel>> Register([FromBody] RegisterUser user, CancellationToken cancellationToken)
    {
        var identity = _externalIdentityReader.Read(User);
        if (identity == null) return Problem(statusCode: StatusCodes.Status403Forbidden, detail: "The access token does not identify a user");

        var result = await _mediator.Send(new RegisterUserRequest { Identity = identity, Model = user, Profile = _externalIdentityReader.ReadProfile(User) }, cancellationToken);
        if (result.IsFailure) return Problem(result.Error);

        var value = result.Value;
        HttpContext.AddResponseHeaderEntityId(value.Id);
        // path-only (relative) Location, see UsersController.Create; not /v1/users/{id} because new users have no permission to read it
        var location = Url.Action(nameof(Get));
        return Created(location, value);
    }
}
