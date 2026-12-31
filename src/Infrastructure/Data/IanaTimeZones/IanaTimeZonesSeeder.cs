using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Extensions;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.IanaTimeZones;
using Desic.Infrastructure.Data.Common.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Infrastructure.Data.IanaTimeZones;

// works like Iso3166CountriesSeeder; the countries have to be seeded first
public sealed class IanaTimeZonesSeeder(ApplicationDbContext context, ILogger<IanaTimeZonesSeeder> logger, TimeProvider timeProvider)
{
    private readonly ApplicationDbContext _context = context;
    private readonly ILogger<IanaTimeZonesSeeder> _logger = logger;
    private readonly TimeProvider _timeProvider = timeProvider;

    private const int DefaultBatchSize = 50;
    private const int LogEventId = LogEvents.SeedIanaTimeZones;

    public Task<SeedResult> SeedAsync(IReadOnlyMinimalEntity by, SeedApplicationDatabaseMethod method, int? batchSize = null, CancellationToken cancellationToken = default)
        => SeedAsync(referenceData: IanaTimeZonesReader.Read(), by: by, method: method, batchSize: batchSize, cancellationToken: cancellationToken);

    // internal so tests can supply the reference data
    internal async Task<SeedResult> SeedAsync(IEnumerable<IanaTimeZoneRecord> referenceData, IReadOnlyMinimalEntity by, SeedApplicationDatabaseMethod method, int? batchSize = null, CancellationToken cancellationToken = default)
    {
        var result = new SeedResult();

        _context.ChangeTracker.Clear(); // the ChangeTracker does not work properly with the ExecuteUpdateAsync calls below, so clear to make sure no existing tracked entities cause issues
        var query = _context.IanaTimeZones.IncludingDeletedUnchecked(); // soft deleted rows are included so they can be restored or kept deleted as needed
        var tableName = nameof(_context.IanaTimeZones);
        if (method != SeedApplicationDatabaseMethod.Full && await query.AnyAsync(cancellationToken))
        {
            _logger.LogDebug(LogEventId, "Skipping {TableName} as it already has records", tableName);
            return result;
        }

        var countryIds = await _context.Iso3166Countries.WhereNotDeleted().ToDictionaryAsync(x => x.Alpha2, x => x.Id, cancellationToken);
        if (countryIds.Count == 0) _logger.LogWarning(LogEventId, "There are no countries, so {TableName} are seeded without a country", tableName); // seeding the countries can be disabled

        _logger.LogDebug(LogEventId, "Updating all records with IsBeingSeeded = true");
        await query.ExecuteUpdateAsync(c => c.SetProperty(p => p.IsBeingSeeded, p => true), cancellationToken);

        _logger.LogDebug(LogEventId, "Starting comparison of data to determine if any records need to be inserted or updated");
        foreach (var batch in referenceData.Chunk(batchSize ?? DefaultBatchSize))
        {
            await SeedBatch(batch: batch, query: query, countryIds: countryIds, by: by, result: result, cancellationToken: cancellationToken);
        }

        // soft deletes (any records with IsBeingSeeded == true since this was set to false for all inserts/updates above)
        _logger.LogDebug(LogEventId, "Determining if any records need to be (soft) deleted");
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        result.Deletes = await query
            .Where(c => c.IsBeingSeeded && c.DeletedOn == null) // one that was already deleted keeps its values
            .ExecuteUpdateAsync(c => c
                .SetProperty(p => p.DeletedById, p => by.Id)
                .SetProperty(p => p.DeletedByTypeId, p => by.SystemEntityType.Id)
                .SetProperty(p => p.DeletedOn, p => now)
                .SetProperty(p => p.ModifiedById, p => by.Id)
                .SetProperty(p => p.ModifiedByTypeId, p => by.SystemEntityType.Id)
                .SetProperty(p => p.ModifiedOn, p => now), cancellationToken);
        await query.Where(c => c.IsBeingSeeded).ExecuteUpdateAsync(c => c.SetProperty(p => p.IsBeingSeeded, p => false), cancellationToken); // the deleted ones are the only ones left

        _logger.LogInformation(LogEventId, "Seeded {TableName}: reference count = {CountReference}, inserts = {CountInserts}, updates = {CountUpdates}, deletes = {CountDeletes}", tableName, result.ReferenceCount, result.Inserts, result.Updates, result.Deletes);
        return result;
    }

    private async Task SeedBatch(IanaTimeZoneRecord[] batch, IQueryable<IanaTimeZone> query, Dictionary<string, Guid> countryIds, IReadOnlyMinimalEntity by, SeedResult result, CancellationToken cancellationToken)
    {
        var names = batch.Select(x => x.Name).ToList();
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var existingByName = await query.AsTracking().Where(x => names.Contains(x.Name)).ToDictionaryAsync(x => x.Name, cancellationToken); // single query per batch
        foreach (var item in batch)
        {
            ++result.ReferenceCount;
            var countryId = FindCountryId(item, countryIds);
            if (!existingByName.TryGetValue(item.Name, out var existing))
            {
                var added = new IanaTimeZone { Id = _context.CreateSequentialGuid(), Name = item.Name, CountryId = countryId, Comments = item.Comments };
                added.SetCreatedAndModifiedBy(by, on: now);
                _context.IanaTimeZones.Add(added);
                ++result.Inserts;
                continue;
            }

            if (existing.CountryId == countryId && existing.Comments == item.Comments && !existing.IsDeleted) continue;
            existing.CountryId = countryId;
            existing.Comments = item.Comments;
            existing.SetNotDeletedAndModifiedBy(by, on: now); // also restores a record that was soft deleted
            ++result.Updates;
        }
        await _context.SaveChangesAsync(cancellationToken);
        await query.Where(x => names.Contains(x.Name)).ExecuteUpdateAsync(c => c.SetProperty(p => p.IsBeingSeeded, p => false), cancellationToken); // not with SaveChanges, which would also set who modified the records that stay the same, and when
        _context.ChangeTracker.Clear(); // no reason to track any inserted/updated items once they are saved
    }

    private static Guid? FindCountryId(IanaTimeZoneRecord item, Dictionary<string, Guid> countryIds)
    {
        if (item.CountryAlpha2 == null || countryIds.Count == 0) return null;
        return countryIds.TryGetValue(item.CountryAlpha2, out var id) ? id : throw new InvalidOperationException($"There is no country with code '{item.CountryAlpha2}' for time zone '{item.Name}'");
    }
}
