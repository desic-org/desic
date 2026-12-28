using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Domain.SystemStatuses;
using DispatchR.Abstractions.Send;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Desic.Application.SystemStatuses.Update;

// waits for the saves that are busy, and once it has succeeded nothing is saved anymore that the mode doesn't allow (see SystemModeInterceptor in Infrastructure)
// the last request counts, so there is no version: switching back always has to work
public sealed class UpdateSystemStatusRequestHandler(ILogger<UpdateSystemStatusRequestHandler> logger, IApplicationDbContext dbContext, IOptions<SystemStatusOptions> options, SystemStatusAccessor statusAccessor) : IRequestHandler<UpdateSystemStatusRequest, Task<Result<SystemStatusModel>>>
{
    private readonly ILogger<UpdateSystemStatusRequestHandler> _logger = logger;
    private readonly IApplicationDbContext _dbContext = dbContext;
    private readonly SystemStatusOptions _options = options.Value;
    private readonly SystemStatusAccessor _statusAccessor = statusAccessor;

    private const int LogEventId = LogEvents.UpdateSystemStatus;

    public async Task<Result<SystemStatusModel>> Handle(UpdateSystemStatusRequest request, CancellationToken cancellationToken)
    {
        var status = await _dbContext.SystemStatuses.AsTracking().SingleOrDefaultAsync(x => x.Id == SystemStatus.SingleId, cancellationToken);
        var isNew = status == null;
        status ??= new SystemStatus { Id = SystemStatus.SingleId };
        var previousMode = status.Mode;
        status.Mode = request.Model.Mode;
        status.Message = string.IsNullOrWhiteSpace(request.Model.Message) ? null : request.Model.Message;
        if (isNew)
        {
            _dbContext.SystemStatuses.Add(status);
        }
        else
        {
            // also saved when they are the same as what was read, since another request can have changed them in the meantime
            var entry = _dbContext.SystemStatuses.Entry(status);
            entry.Property(x => x.Mode).IsModified = true;
            entry.Property(x => x.Message).IsModified = true;
        }

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is DbUpdateConcurrencyException or UniqueConstraintException)
        {
            return new ConflictError(ConflictReason.ChangedConcurrently, "Someone else changed the mode of the system for the first time at the same moment, try again");
        }

        _statusAccessor.Status = CurrentSystemStatus.Create(status, _options); // what is read in the rest of this request

        // this log is the only history, and changing the mode affects everyone
        _logger.LogWarning(LogEventId, "User {UserId} changed the mode of the system from {PreviousSystemMode} to {SystemMode}, with the message: {SystemMessage}", request.CurrentUser.Id, previousMode, status.Mode, status.Message);

        return SystemStatusModel.From(status, _options, request.CurrentUser);
    }
}
