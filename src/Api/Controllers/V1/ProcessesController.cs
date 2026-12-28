using Desic.Api.Common;
using Desic.Api.Dtos;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Processes;
using Desic.Application.Processes.Get;
using Desic.Application.Processes.List;
using Desic.Domain.Authorization;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace Desic.Api.Controllers.V1;

[Description("A process is work that the system does by itself, such as filling the database. A process can create or change other items. You can then find its id and name in `created.by` and `modified.by` of these items, with `proc` as the key of the type. There is no operation to start, stop or change a process.")]
[Route("v1/[controller]")]
public class ProcessesController(ILogger<ProcessesController> logger, IMediator mediator) : ApiControllerBase
{
    private readonly ILogger<ProcessesController> _logger = logger;
    private readonly IMediator _mediator = mediator;

    /// <summary>List processes</summary>
    /// <remarks>
    /// The list is in order of name, unless you choose another order with <c>OrderBy</c>. For the newest processes first, use <c>OrderBy=StartedOn</c> with <c>Asc=false</c>. The maximum <c>Count</c> is 100.
    ///
    /// <c>status</c> comes from the dates. A process that stopped unexpectedly, e.g. because of a crash, can keep the status <c>Started</c>.
    /// </remarks>
    [HttpGet]
    [RequirePermission(Permissions.Processes.Read)]
    [ProducesResponseType(typeof(ListProcessesResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ListProcessesResult>> List([FromQuery] Pagination pagination, [FromQuery] ProcessesFilter filter, [FromQuery] OrderingMethodFromQuery<ProcessesOrderingProperty> orderingMethodFromQuery, CancellationToken cancellationToken)
    {
        var orderingMethod = ConvertOrderingMethod(orderingMethodFromQuery, out var problemResult, _logger, LogEvents.ListProcesses);
        if (orderingMethod == null) return problemResult!;

        var request = new ListProcessesRequest
        {
            Pagination = pagination,
            OrderingMethod = orderingMethod,
            Filter = filter,
        };
        var result = await _mediator.Send(request, cancellationToken);

        return ToActionResult(result);
    }

    /// <summary>Get a process</summary>
    /// <remarks>
    /// The answer has the same values as the list. A process that stopped unexpectedly, e.g. because of a crash, can keep the status <c>Started</c>.
    /// </remarks>
    /// <param name="id">The id of the process.</param>
    /// <response code="404">There is no process with this id.</response>
    [HttpGet("{id}")]
    [RequirePermission(Permissions.Processes.Read)]
    [ProducesResponseType(typeof(ProcessModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProcessModel>> Get([FromRoute] Guid id, CancellationToken cancellationToken)
        => ToActionResult(await _mediator.Send(new GetProcessByIdRequest { Id = id }, cancellationToken));
}
