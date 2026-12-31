using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Extensions;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.Roles;
using Desic.Infrastructure.Data.Common.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Infrastructure.Data.Roles;

// adds missing system roles and restores soft deleted ones; there are no fast/full methods or option to disable it (unlike other seeders) because authorization depends on these roles
public sealed class RolesSeeder(ApplicationDbContext context, ILogger<RolesSeeder> logger, TimeProvider timeProvider)
{
    private readonly ApplicationDbContext _context = context;
    private readonly ILogger<RolesSeeder> _logger = logger;
    private readonly TimeProvider _timeProvider = timeProvider;

    private const int LogEventId = LogEvents.SeedRoles;

    public async Task<SeedResult> SeedAsync(IReadOnlyMinimalEntity by, CancellationToken cancellationToken = default)
    {
        var items = SystemRoles.All().Select(x => x.ToEntity()).ToList();
        var ids = items.Select(x => x.Id).ToList();
        var existing = await _context.Roles.IncludingDeletedUnchecked().AsTracking().Where(x => ids.Contains(x.Id)).ToListAsync(cancellationToken);
        var itemsToAdd = items.ExceptBy(existing.Select(x => x.Id), x => x.Id).ToList();
        var itemsToRestore = existing.Where(x => x.IsDeleted).ToList();
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        foreach (var item in itemsToAdd) item.SetCreatedAndModifiedBy(by, on: now);
        foreach (var item in itemsToRestore) item.SetNotDeletedAndModifiedBy(by, on: now);

        _context.Roles.AddRange(itemsToAdd);
        await _context.SaveChangesAsync(cancellationToken);
        _context.ChangeTracker.Clear(); // no reason to track entities after the changes have been saved

        var result = new SeedResult { ReferenceCount = items.Count, Inserts = itemsToAdd.Count, Updates = itemsToRestore.Count };
        _logger.LogInformation(LogEventId, "Seeded {TableName}: reference count = {CountReference}, inserts = {CountInserts}, updates = {CountUpdates}", nameof(_context.Roles), result.ReferenceCount, result.Inserts, result.Updates);
        return result;
    }
}
