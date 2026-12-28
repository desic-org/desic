using Desic.Api.Common;
using Desic.Api.Dtos;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.EntityTypes;
using Desic.Application.EntityTypes.Get;
using Desic.Application.EntityTypes.List;
using Desic.Domain.Authorization;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace Desic.Api.Controllers.V1;

[Description("The kinds of items that this api knows, e.g. `user`. You need their keys for filters such as `CreatedByTypeKey`. There is no operation to change them.")]
[Route("v1/[controller]")]
public class EntityTypesController(ILogger<EntityTypesController> logger, IMediator mediator) : ApiControllerBase
{
    private readonly ILogger<EntityTypesController> _logger = logger;
    private readonly IMediator _mediator = mediator;

    /// <summary>List entity types</summary>
    /// <remarks>
    /// The list is in order of name, unless you choose another order with <c>OrderBy</c>. The maximum <c>Count</c> is 200.
    /// </remarks>
    [HttpGet]
    [RequirePermission(Permissions.EntityTypes.Read)]
    [ProducesResponseType(typeof(ListEntityTypesResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ListEntityTypesResult>> List([FromQuery] Pagination pagination, [FromQuery] EntityTypesFilter filter, [FromQuery] OrderingMethodFromQuery<EntityTypesOrderingProperty> orderingMethodFromQuery, CancellationToken cancellationToken)
    {
        var orderingMethod = ConvertOrderingMethod(orderingMethodFromQuery, out var problemResult, _logger, LogEvents.ListEntityTypes);
        if (orderingMethod == null) return problemResult!;

        var request = new ListEntityTypesRequest
        {
            Pagination = pagination,
            OrderingMethod = orderingMethod,
            Filter = filter,
        };
        var result = await _mediator.Send(request, cancellationToken);

        return ToActionResult(result);
    }

    /// <summary>Get an entity type</summary>
    /// <remarks>
    /// The answer has the same values as the list. To find an entity type by its key, use the list with <c>Key</c>.
    /// </remarks>
    /// <param name="id">The id of the entity type, which is not its key.</param>
    /// <response code="404">There is no entity type with this id.</response>
    [HttpGet("{id}")]
    [RequirePermission(Permissions.EntityTypes.Read)]
    [ProducesResponseType(typeof(EntityTypeModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EntityTypeModel>> Get([FromRoute] Guid id, CancellationToken cancellationToken)
        => ToActionResult(await _mediator.Send(new GetEntityTypeByIdRequest { Id = id }, cancellationToken));
}
