using Desic.Api.Common;
using Desic.Application.Common.Models;
using Desic.Application.IanaTimeZones.List;
using DispatchR;
using Microsoft.AspNetCore.Mvc;

namespace Desic.Api.Controllers.V1;

[Route("v1/[controller]")]
public class IanaTimeZonesController(IMediator mediator) : ApiControllerBase
{
    private readonly IMediator _mediator = mediator;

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
