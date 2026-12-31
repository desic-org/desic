using Desic.Application.Common;
using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using DispatchR.Abstractions.Send;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Processes.Get;

public sealed class GetProcessByIdRequestHandler(ILogger<GetProcessByIdRequestHandler> logger, IApplicationDbContext dbContext) : IRequestHandler<GetProcessByIdRequest, Task<Result<ProcessModel>>>
{
    private readonly ILogger<GetProcessByIdRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;

    private const int LogEventId = LogEvents.GetProcess;

    public async Task<Result<ProcessModel>> Handle(GetProcessByIdRequest request, CancellationToken cancellationToken)
    {
        var process = await _dbContext.Processes.WhereNotDeleted().GetEntityByIdAsync(id: request.Id, cancellationToken: cancellationToken);
        if (process == null)
        {
            _logger.LogDebug(LogEventId, "Process with id {ProcessId} not found", request.Id);
            return ProcessErrors.NotFound(request.Id);
        }
        return new ProcessModel(process);
    }
}
