using Desic.Api.Common;
using Desic.Application.Common.Models;
using Desic.Application.IanaTimeZones.List;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace Desic.Api.Controllers.V1;

[Description("The time zones that you can choose for a person. They are from the time zone database of IANA.")]
[Route("v1/[controller]")]
public class IanaTimeZonesController(IMediator mediator) : ApiControllerBase
{
    private readonly IMediator _mediator = mediator;

    /// <summary>List time zones</summary>
    /// <remarks>
    /// The list is always in order of name. The maximum <c>Count</c> is 1000, which is more than there are. So you can get all of them with one request.
    /// </remarks>
    [HttpGet]
    [AnyRegisteredUser] // everyone can choose the time zone of their own details; the list, with the names of the countries, is public data
    [ProducesResponseType(typeof(ListIanaTimeZonesResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ListIanaTimeZonesResult>> List([FromQuery] Pagination pagination, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new ListIanaTimeZonesRequest { Pagination = pagination }, cancellationToken);

        return ToActionResult(result);
    }
}
