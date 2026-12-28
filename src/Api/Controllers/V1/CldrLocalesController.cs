using Desic.Api.Common;
using Desic.Application.CldrLocales.List;
using Desic.Application.Common.Models;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace Desic.Api.Controllers.V1;

[Description("The locales that you can choose for a person. A locale is a language with a region, and says for example how to show dates. They are from the CLDR of Unicode.")]
[Route("v1/[controller]")]
public class CldrLocalesController(IMediator mediator) : ApiControllerBase
{
    private readonly IMediator _mediator = mediator;

    /// <summary>List locales</summary>
    /// <remarks>
    /// The list is always in order of tag. The maximum <c>Count</c> is 1000, which is more than there are. So you can get all of them with one request.
    /// </remarks>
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
