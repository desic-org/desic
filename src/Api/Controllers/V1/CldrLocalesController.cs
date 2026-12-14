using Desic.Api.Common;
using Desic.Application.CldrLocales.List;
using Desic.Application.Common.Models;
using DispatchR;
using Microsoft.AspNetCore.Mvc;

namespace Desic.Api.Controllers.V1;

[Route("v1/[controller]")]
public class CldrLocalesController(IMediator mediator) : ApiControllerBase
{
    private readonly IMediator _mediator = mediator;

    [HttpGet]
    [AnyRegisteredUser] // everyone can choose the locale of their own details
    [ProducesResponseType(typeof(ListCldrLocalesResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ListCldrLocalesResult>> List([FromQuery] Pagination pagination, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new ListCldrLocalesRequest { Pagination = pagination }, cancellationToken);

        return ToActionResult(result);
    }
}
