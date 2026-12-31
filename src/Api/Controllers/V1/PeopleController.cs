using Desic.Api.Common;
using Desic.Api.Dtos;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.People;
using Desic.Application.People.Create;
using Desic.Application.People.Delete;
using Desic.Application.People.Get;
using Desic.Application.People.List;
using Desic.Application.People.Update;
using Desic.Application.People.UpdateContactDetails;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace Desic.Api.Controllers.V1;

[Description("A person has names, a locale, a time zone, email addresses and phone numbers. Every user has a person, but there are also people without a user.\n\n"
    + "Some values of a person who has a user come from the identity provider: the api takes them from the access token of the user. This happens when they register, and when a newer token has other values. You can't change these values with this api. If a newer token doesn't have a value anymore, the person keeps it, and you can change it from then on.\n\n"
    + "Only administrators can change the person of an administrator. For everyone else the answer is a 403. For your own person, see Me.")]
[Route("v1/[controller]")]
public class PeopleController(ILogger<PeopleController> logger, IMediator mediator, CurrentUserAccessor currentUserAccessor) : ApiControllerBase
{
    private readonly ILogger<PeopleController> _logger = logger;
    private readonly IMediator _mediator = mediator;
    private readonly CurrentUserAccessor _currentUserAccessor = currentUserAccessor;

    private CurrentUser CurrentUser => _currentUserAccessor.User!; // set because the actions require a registered user

    /// <summary>List people</summary>
    /// <remarks>
    /// The people in the list only show their names. Use <c>GET /v1/people/{id}</c> to see the other values.
    ///
    /// The list is in order of display name, unless you choose another order with <c>OrderBy</c>. People without a display name come first. The maximum <c>Count</c> is 100.
    ///
    /// <c>Deleted=Include</c> and <c>Deleted=Only</c> also need the permission <c>people.read-deleted</c>.
    /// </remarks>
    // without ETags, since those are for a single person: retrieve the person before changing it
    [HttpGet]
    [RequirePermission(Permissions.People.Read)]
    [ProducesResponseType(typeof(ListPeopleResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ListPeopleResult>> List([FromQuery] Pagination pagination, [FromQuery] PeopleFilter filter, [FromQuery] OrderingMethodFromQuery<PeopleOrderingProperty> orderingMethodFromQuery, CancellationToken cancellationToken)
    {
        var orderingMethod = ConvertOrderingMethod(orderingMethodFromQuery, out var problemResult, _logger, LogEvents.ListPeople);
        if (orderingMethod == null) return problemResult!;

        var request = new ListPeopleRequest
        {
            CurrentUser = CurrentUser,
            Pagination = pagination,
            OrderingMethod = orderingMethod,
            Filter = filter,
        };
        var result = await _mediator.Send(request, cancellationToken);

        return ToActionResult(result);
    }

    /// <summary>Get a person</summary>
    /// <remarks>
    /// The answer only has <c>emailAddresses</c> and <c>phoneNumbers</c> if you have the permission <c>people.read-contact-details</c>, or if this is your own person. A deleted person has the ones that the person had when it was deleted.
    ///
    /// To change the person or the contact details, you need the <c>ETag</c> of this answer. The <c>ETag</c> and <c>modified</c> cover both.
    ///
    /// <c>Deleted=Include</c> and <c>Deleted=Only</c> also need the permission <c>people.read-deleted</c>.
    /// </remarks>
    /// <param name="id">The id of the person.</param>
    /// <response code="404">There is no person with this id, or <c>Deleted</c> leaves it out.</response>
    // the email addresses and phone numbers are only in the response with people.read-contact-details
    [HttpGet("{id}")]
    [RequirePermission(Permissions.People.Read)]
    [ReturnsETag]
    [ProducesResponseType(typeof(PersonModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PersonModel>> Get([FromRoute] Guid id, [FromQuery(Name = nameof(SoftDeletableFilter.Deleted)), DefaultValue(DeletedItems.Exclude), Description(DeletedDescription)] DeletedItems deleted, CancellationToken cancellationToken)
    {
        // attaches the person id to every log written while handling the request (including the handler's)
        using var loggerScope = _logger.BeginScope("PersonId:{PersonId}", id);

        var request = new GetPersonByIdRequest { CurrentUser = CurrentUser, Deleted = deleted, Id = id };
        var result = await _mediator.Send(request, cancellationToken);
        if (result.IsSuccess) HttpContext.AddResponseHeaderETag(result.Value.Version);

        return ToActionResult(result);
    }

    /// <summary>Create a person</summary>
    /// <remarks>
    /// This creates a person without a user, and you can't add a user later. Add email addresses and phone numbers with <c>PUT /v1/people/{id}/contact-details</c>.
    ///
    /// If you send a <c>locale</c>, it has to be in <c>GET /v1/cldr-locales</c>, and a <c>timeZone</c> has to be in <c>GET /v1/iana-time-zones</c>, with the same capitals. Otherwise the answer is a 400.
    /// </remarks>
    // creates a person without a user (a contact); the values are always the user's own, whatever sources or user id the body has
    [HttpPost]
    [RequirePermission(Permissions.People.Create)]
    [ReturnsETag]
    [ProducesResponseType(typeof(PersonModel), StatusCodes.Status201Created)] // body only with "Prefer: return=representation"
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PersonModel>> Create([FromBody] CreatePerson person, [FromHeader(Name = Headers.Keys.Prefer)] string? preferHeaderValue, CancellationToken cancellationToken)
    {
        var request = new CreatePersonRequest { Model = person, ReturnRepresentation = Headers.Values.IsPreferRepresentation(preferHeaderValue) };
        var resultCreate = await _mediator.Send(request, cancellationToken);
        if (resultCreate.IsFailure) return Problem(resultCreate.Error);
        var value = resultCreate.Value;
        _logger.LogDebug(LogEvents.CreatePerson, "Adding {HeaderName} response header with value {EntityId}", Headers.Keys.EntityId, value.Id);
        HttpContext.AddResponseHeaderEntityId(value.Id);
        HttpContext.AddResponseHeaderETag(value.Version);
        // 201 with a path-only (relative) Location, as for users; the body is only included when requested ("Prefer: return=representation")
        var location = Url.Action(nameof(Get), new { id = value.Id });
        return Created(location, value.Model);
    }

    /// <summary>Change a person</summary>
    /// <remarks>
    /// You can't change a value that comes from the identity provider: send the same value again. The properties of the person that end with <c>Source</c> show which values these are.
    ///
    /// A new <c>locale</c> has to be in <c>GET /v1/cldr-locales</c>, and a new <c>timeZone</c> in <c>GET /v1/iana-time-zones</c>, with the same capitals. You can keep the current value, even if it isn't there. If a value is not allowed, the answer is a 400.
    ///
    /// Only administrators can change the person of an administrator. Otherwise the answer is a 403. To change your own person without a permission, use <c>PUT /v1/me/person</c>.
    /// </remarks>
    /// <param name="id">The id of the person.</param>
    /// <response code="404">There is no person with this id, or it is deleted.</response>
    // replaces the values that can be edited (null clears one, except the display name, which is required); the values that come from the identity provider can't be changed, the same value is accepted
    [HttpPut("{id}")]
    [RequirePermission(Permissions.People.Update)]
    [ReturnsETag]
    [ProducesResponseType(typeof(PersonModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult<PersonModel>> Update([FromRoute] Guid id, [FromBody] UpdatePerson person, [FromHeader(Name = Headers.Keys.IfMatch)] string? ifMatchHeaderValue, CancellationToken cancellationToken)
    {
        using var loggerScope = _logger.BeginScope("PersonId:{PersonId}", id);

        if (!TryReadIfMatch(ifMatchHeaderValue, out var version, out var problemResult)) return problemResult;

        var result = await _mediator.Send(new UpdatePersonRequest { CurrentUser = CurrentUser, Id = id, Model = person, Version = version }, cancellationToken);
        if (result.IsSuccess) HttpContext.AddResponseHeaderETag(result.Value.Version);

        return ToActionResult(result);
    }

    /// <summary>Change the contact details of a person</summary>
    /// <remarks>
    /// This replaces all email addresses and phone numbers of the person. An item that you leave out is removed, and an empty list removes all of them.
    ///
    /// Each list can have at most 10 items, and the same address or number only once. For email addresses, capitals don't make a difference. If a list isn't empty, exactly one of its items has <c>isPrimary</c> with <c>true</c>.
    ///
    /// An email address or phone number that comes from the identity provider has to stay in its list. The only thing that you can change is <c>isPrimary</c>. If something is not allowed, the answer is a 400 and nothing is saved.
    ///
    /// Use the <c>ETag</c> of the person, which also covers the contact details. Only administrators can change the contact details of an administrator. Otherwise the answer is a 403.
    /// </remarks>
    /// <param name="id">The id of the person.</param>
    /// <response code="404">There is no person with this id, or it is deleted.</response>
    // replaces all email addresses and phone numbers of the person; both people.update and people.read-contact-details are needed
    // the ones that come from the identity provider must be in the lists (they can't be removed), and an address is the same ignoring case only for those
    [HttpPut("{id}/contact-details")]
    [RequirePermission(Permissions.People.Update)]
    [RequirePermission(Permissions.People.ReadContactDetails)]
    [ReturnsETag]
    [ProducesResponseType(typeof(PersonModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult<PersonModel>> UpdateContactDetails([FromRoute] Guid id, [FromBody] UpdateContactDetails contactDetails, [FromHeader(Name = Headers.Keys.IfMatch)] string? ifMatchHeaderValue, CancellationToken cancellationToken)
    {
        using var loggerScope = _logger.BeginScope("PersonId:{PersonId}", id);

        if (!TryReadIfMatch(ifMatchHeaderValue, out var version, out var problemResult)) return problemResult;

        var result = await _mediator.Send(new UpdateContactDetailsRequest { CurrentUser = CurrentUser, PersonId = id, Model = contactDetails, Version = version }, cancellationToken);
        if (result.IsSuccess) HttpContext.AddResponseHeaderETag(result.Value.Version);

        return ToActionResult(result);
    }

    /// <summary>Delete a person</summary>
    /// <remarks>
    /// You can't undo this. Afterwards you need the permission <c>people.read-deleted</c> to get the person.
    ///
    /// You can't delete a person who has a user. Delete the user instead, with <c>DELETE /v1/users/{id}</c>. That also deletes the person.
    /// </remarks>
    /// <param name="id">The id of the person.</param>
    /// <response code="404">There is no person with this id, or it is already deleted.</response>
    /// <response code="409">The person has a user, or someone changed the person at the same moment. <c>type</c> says which of these it is. In the second case you can try again.</response>
    // permanent; the person's contact details stay as they are, and can only be read with the deleted person; a person who belongs to a user can only be deleted by deleting the user
    [HttpDelete("{id}")]
    [RequirePermission(Permissions.People.Delete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete([FromRoute] Guid id, CancellationToken cancellationToken)
    {
        using var loggerScope = _logger.BeginScope("PersonId:{PersonId}", id);

        return ToNoContentResult(await _mediator.Send(new DeletePersonRequest { Id = id }, cancellationToken));
    }
}
