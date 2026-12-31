using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Extensions;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.Labels;
using Desic.Infrastructure.Data.Common.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Infrastructure.Data.Labels;

public sealed class LabelsSeeder(ApplicationDbContext context, ILogger<LabelsSeeder> logger, TimeProvider timeProvider)
{
    private readonly ApplicationDbContext _context = context;
    private readonly ILogger<LabelsSeeder> _logger = logger;
    private readonly TimeProvider _timeProvider = timeProvider;

    private const int LogEventId = LogEvents.SeedLabels;

    public async Task<SeedResult> SeedAsync(IReadOnlyMinimalEntity by, SeedApplicationDatabaseMethod method, CancellationToken cancellationToken = default)
    {
        var result = new SeedResult();
        var dbSet = _context.Labels;
        var query = dbSet.IncludingDeletedUnchecked(); // soft deleted rows are included since they still exist (and occupy keys)
        var tableName = nameof(_context.Labels);

        var any = await query.AnyAsync(cancellationToken);
        if (any && method != SeedApplicationDatabaseMethod.Full)
        {
            _logger.LogDebug(LogEventId, "Skipping {TableName} as it already has records", tableName);
            return result;
        }

        var items = SystemLabels.AllAsEntities().ToList();
        result.ReferenceCount = items.Count;
        if (!any) // fast method
        {
            await dbSet.AddRangeAsync(items, cancellationToken);
            result.Inserts = await _context.SaveChangesAsync(cancellationToken);
        }
        else // full method
        {
            var itemsToAdd = new List<Label>();
            var ids = items.Select(x => x.Id).ToList();
            var existingById = await query.AsTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken); // single query
            foreach (var item in items)
            {
                if (!existingById.TryGetValue(item.Id, out var existing)) // inserts
                {
                    itemsToAdd.Add(item);
                    ++result.Inserts;
                }
                else // updates
                {
                    if (existing.Name != item.Name) // so result.Updates will accurately reflect if an update occurred
                    {
                        existing.Name = item.Name;
                        existing.SetNotDeletedAndModifiedBy(by, on: _timeProvider.GetUtcNow().UtcDateTime);
                        ++result.Updates;
                    }
                }
            }
            await dbSet.AddRangeAsync(itemsToAdd, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            // no deletes
        }
        _context.ChangeTracker.Clear(); // no reason to track entities after the changes have been saved

        _logger.LogInformation(LogEventId, "Seeded {TableName}: reference count = {CountReference}, inserts = {CountInserts}, updates = {CountUpdates}, deletes = {CountDeletes}", tableName, result.ReferenceCount, result.Inserts, result.Updates, result.Deletes);
        return result;
    }
}
