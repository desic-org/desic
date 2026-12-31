using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Labels.Get;

public sealed class GetLabelByIdRequestHandler(ILogger<GetLabelByIdRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<GetLabelByIdRequest, Task<Result<LabelModel>>>
{
    private readonly ILogger<GetLabelByIdRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.GetLabel;

    public async Task<Result<LabelModel>> Handle(GetLabelByIdRequest request, CancellationToken cancellationToken)
    {
        var label = await _dbContext.Labels.WhereNotDeleted().GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (label == null)
        {
            _logger.LogDebug(LogEventId, "Label with id {LabelId} not found", request.Id);
            return LabelErrors.NotFound(request.Id);
        }
        return new LabelModel(label);
    }
}
