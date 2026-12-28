using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.Extensions.Logging;

namespace Desic.Application.EntityTypes.Get;

public sealed class GetEntityTypeByIdRequestHandler(ILogger<GetEntityTypeByIdRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<GetEntityTypeByIdRequest, Task<Result<EntityTypeModel>>>
{
    private readonly ILogger<GetEntityTypeByIdRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.GetEntityType;

    public async Task<Result<EntityTypeModel>> Handle(GetEntityTypeByIdRequest request, CancellationToken cancellationToken)
    {
        var entityType = await _dbContext.EntityTypes.GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (entityType == null)
        {
            _logger.LogDebug(LogEventId, "Entity type with id {EntityTypeId} not found", request.Id);
            return EntityTypeErrors.NotFound(request.Id);
        }
        return new EntityTypeModel(entityType);
    }
}
