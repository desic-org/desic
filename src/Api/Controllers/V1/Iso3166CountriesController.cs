using Desic.Api.Common;
using Desic.Api.Dtos;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Iso3166Countries;
using Desic.Application.Iso3166Countries.List;
using Desic.Domain.Authorization;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace Desic.Api.Controllers.V1;

[Description("The countries of ISO 3166-1, with their codes. There is no operation to change them.")]
[Route("v1/[controller]")]
public class Iso3166CountriesController(ILogger<Iso3166CountriesController> logger, IMediator mediator) : ApiControllerBase
{
    private readonly ILogger<Iso3166CountriesController> _logger = logger;
    private readonly IMediator _mediator = mediator;

    /// <summary>List countries</summary>
    /// <remarks>
    /// The list is in order of name, unless you choose another order with <c>OrderBy</c>. The maximum <c>Count</c> is 300, which is more than there are. So you can get all of them with one request.
    /// </remarks>
    [HttpGet]
    [RequirePermission(Permissions.Countries.Read)]
    [ProducesResponseType(typeof(ListIso3166CountriesResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ListIso3166CountriesResult>> List([FromQuery] Pagination pagination, [FromQuery] Iso3166CountriesFilter filter, [FromQuery] OrderingMethodFromQuery<Iso3166CountriesOrderingProperty> orderingMethodFromQuery, CancellationToken cancellationToken)
    {
        var orderingMethod = ConvertOrderingMethod(orderingMethodFromQuery, out var problemResult, _logger, LogEvents.ListIso3166Countries);
        if (orderingMethod == null) return problemResult!;

        var request = new ListIso3166CountriesRequest
        {
            Pagination = pagination,
            OrderingMethod = orderingMethod,
            Filter = filter,
        };
        var result = await _mediator.Send(request, cancellationToken);

        return ToActionResult(result);
    }
}
