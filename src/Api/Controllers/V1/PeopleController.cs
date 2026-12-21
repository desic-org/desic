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

[Route("v1/[controller]")]
public class PeopleController(ILogger<PeopleController> logger, IMediator mediator, CurrentUserAccessor currentUserAccessor) : ApiControllerBase
{
    private readonly ILogger<PeopleController> _logger = logger;
    private readonly IMediator _mediator = mediator;
    private readonly CurrentUserAccessor _currentUserAccessor = currentUserAccessor;

    private CurrentUser CurrentUser => _currentUserAccessor.User!; // set because the actions require a registered user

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

    // permanent, together with the person's contact details; a person who belongs to a user can only be deleted by deleting the user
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
