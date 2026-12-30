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
using Desic.Application.Users.SuggestUsername;
using DispatchR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace Desic.Api.Controllers.V1;

// the calling user
[Description("Your own user and person. The api takes them from your access token, so these operations have no id, and you don't need a permission for them.")]
[Route("v1/[controller]")]
public class MeController(IMediator mediator, IExternalIdentityReader externalIdentityReader, CurrentUserAccessor currentUserAccessor) : ApiControllerBase
{
    private readonly IMediator _mediator = mediator;
    private readonly IExternalIdentityReader _externalIdentityReader = externalIdentityReader;
    private readonly CurrentUserAccessor _currentUserAccessor = currentUserAccessor;

    private CurrentUser CurrentUser => _currentUserAccessor.User!; // set because the actions that use it require a registered user

    /// <summary>Get your own user</summary>
    /// <remarks>
    /// The answer also has your permissions, and what you chose for how you see the website.
    ///
    /// If you aren't registered yet, the answer is a 403 with the <c>type</c> <c>urn:problem-type:user-not-registered</c>.
    /// </remarks>
    /// <response code="404">Your user was deleted during this request.</response>
    [HttpGet]
    [AnyRegisteredUser]
    [ProducesResponseType(typeof(CurrentUserModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CurrentUserModel>> Get(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetCurrentUserDetailsRequest { CurrentUser = CurrentUser }, cancellationToken);

        return ToActionResult(result);
    }

    /// <summary>Get your own access</summary>
    /// <remarks>
    /// The answer has your roles and permissions, and shows where each permission comes from.
    /// </remarks>
    /// <response code="404">Your user was deleted during this request.</response>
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

    /// <summary>Get your own person</summary>
    /// <remarks>
    /// The answer has your names, locale and time zone, and also your email addresses and phone numbers. To change any of these, you need the <c>ETag</c> of this answer.
    /// </remarks>
    /// <response code="404">Your user was deleted during this request.</response>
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

    /// <summary>Change your own person</summary>
    /// <remarks>
    /// You can't change a value that comes from the identity provider: send the same value again. The properties of the person that end with <c>Source</c> show which values these are.
    ///
    /// A new <c>locale</c> has to be in <c>GET /v1/cldr-locales</c>, and a new <c>timeZone</c> in <c>GET /v1/iana-time-zones</c>, with the same capitals. You can keep the current value, even if it isn't there. If a value is not allowed, the answer is a 400.
    ///
    /// The person also changes when your access token has other values than before. So your own request can be the reason for a 412. Get your person again, and try again with the new <c>ETag</c>.
    /// </remarks>
    /// <response code="404">Your user was deleted during this request.</response>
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

    /// <summary>Change your own contact details</summary>
    /// <remarks>
    /// This replaces all email addresses and phone numbers of the person. An item that you leave out is removed, and an empty list removes all of them.
    ///
    /// Each list can have at most 10 items, and the same address or number only once. For email addresses, capitals don't make a difference. If a list isn't empty, exactly one of its items has <c>isPrimary</c> with <c>true</c>.
    ///
    /// An email address or phone number that comes from the identity provider has to stay in its list. The only thing that you can change is <c>isPrimary</c>. If something is not allowed, the answer is a 400 and nothing is saved.
    ///
    /// Use the <c>ETag</c> of your person, which also covers the contact details. The person also changes when your access token has other values than before, so your own request can be the reason for a 412.
    /// </remarks>
    /// <response code="404">Your user was deleted during this request.</response>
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

    /// <summary>Get a suggestion for your username</summary>
    /// <remarks>
    /// Use this before you register with <c>POST /v1/me</c>. The suggestion is made from the values of your access token: your username at the identity provider, your email address (only what is before the <c>@</c>) or your name. You can also register with another username.
    ///
    /// The suggestion can already be in use by someone else. You only see that when you register: the answer is then a 409.
    ///
    /// You can also use this when you are already registered. Your username stays the same.
    /// </remarks>
    // only uses the token, so it needs no registered user, and doesn't look up whether there is one
    [HttpGet("username-suggestion")]
    [Authorize(Policy = AuthenticationExtensions.ValidTokenPolicy)] // the caller isn't registered yet
    [ProducesResponseType(typeof(SuggestUsernameResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<SuggestUsernameResult>> SuggestUsername(CancellationToken cancellationToken)
    {
        if (_externalIdentityReader.Read(User) == null) return UnknownLoginProblem();

        var request = new SuggestUsernameRequest { PreferredUsername = _externalIdentityReader.ReadPreferredUsername(User), Profile = _externalIdentityReader.ReadProfile(User) };
        return ToActionResult(await _mediator.Send(request, cancellationToken));
    }

    /// <summary>Register yourself</summary>
    /// <remarks>
    /// This creates a user for the login of your access token, and a person with the values that the token has: names, locale, time zone, email address and phone number. You only choose the username, and <c>GET /v1/me/username-suggestion</c> can suggest one.
    ///
    /// The <c>locale</c> and <c>timeZone</c> of the body are only used if the token doesn't have a valid one. They need the right notation, but don't have to be in <c>GET /v1/cldr-locales</c> and <c>GET /v1/iana-time-zones</c>. A value with another notation is ignored without an error. <c>GET /v1/me</c> shows which values were saved.
    ///
    /// The new user has no roles or permissions.
    /// </remarks>
    /// <response code="201">You are registered. The answer has your new user.</response>
    /// <response code="409">This login is already registered, or the username is already in use. <c>type</c> says which of the two it is. The login of a disabled or deleted user also counts as registered, and the username of a deleted user stays in use.</response>
    // creates a user for the login identified by the access token
    [HttpPost]
    [Authorize(Policy = AuthenticationExtensions.ValidTokenPolicy)] // the caller isn't registered yet
    [ProducesResponseType(typeof(UserModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserModel>> Register([FromBody] RegisterUser user, CancellationToken cancellationToken)
    {
        var identity = _externalIdentityReader.Read(User);
        if (identity == null) return UnknownLoginProblem();

        var result = await _mediator.Send(new RegisterUserRequest { Identity = identity, Model = user, Profile = _externalIdentityReader.ReadProfile(User) }, cancellationToken);
        if (result.IsFailure) return Problem(result.Error);

        var value = result.Value;
        HttpContext.AddResponseHeaderEntityId(value.Id);
        // path-only (relative) Location, see UsersController.Create; not /v1/users/{id} because new users have no permission to read it
        var location = Url.Action(nameof(Get));
        return Created(location, value);
    }

    private ObjectResult UnknownLoginProblem() => Problem(statusCode: StatusCodes.Status403Forbidden, detail: "The access token does not identify a user");
}
