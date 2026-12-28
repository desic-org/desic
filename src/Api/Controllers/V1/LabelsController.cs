using Desic.Api.Common;
using Desic.Api.Dtos;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Labels;
using Desic.Application.Labels.Get;
using Desic.Application.Labels.List;
using Desic.Domain.Authorization;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace Desic.Api.Controllers.V1;

[Description("A label is a name for who did something when it wasn't a user, e.g. `System`. You can find its id and name in `created.by`, `modified.by` and `deleted.by` of other items, with `labl` as the key of the type. There is no operation to change labels.")]
[Route("v1/[controller]")]
public class LabelsController(ILogger<LabelsController> logger, IMediator mediator) : ApiControllerBase
{
    private readonly ILogger<LabelsController> _logger = logger;
    private readonly IMediator _mediator = mediator;

    /// <summary>List labels</summary>
    /// <remarks>
    /// The list is in order of name, unless you choose another order with <c>OrderBy</c>. The maximum <c>Count</c> is 100.
    /// </remarks>
    [HttpGet]
    [RequirePermission(Permissions.Labels.Read)]
    [ProducesResponseType(typeof(ListLabelsResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ListLabelsResult>> List([FromQuery] Pagination pagination, [FromQuery] LabelsFilter filter, [FromQuery] OrderingMethodFromQuery<LabelsOrderingProperty> orderingMethodFromQuery, CancellationToken cancellationToken)
    {
        var orderingMethod = ConvertOrderingMethod(orderingMethodFromQuery, out var problemResult, _logger, LogEvents.ListLabels);
        if (orderingMethod == null) return problemResult!;

        var request = new ListLabelsRequest
        {
            Pagination = pagination,
            OrderingMethod = orderingMethod,
            Filter = filter,
        };
        var result = await _mediator.Send(request, cancellationToken);

        return ToActionResult(result);
    }

    /// <summary>Get a label</summary>
    /// <remarks>
    /// The answer has the same values as the list.
    /// </remarks>
    /// <param name="id">The id of the label.</param>
    /// <response code="404">There is no label with this id.</response>
    [HttpGet("{id}")]
    [RequirePermission(Permissions.Labels.Read)]
    [ProducesResponseType(typeof(LabelModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LabelModel>> Get([FromRoute] Guid id, CancellationToken cancellationToken)
        => ToActionResult(await _mediator.Send(new GetLabelByIdRequest { Id = id }, cancellationToken));
}
