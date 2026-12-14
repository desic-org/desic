using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Extensions;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.Iso3166Countries;
using Desic.Infrastructure.Data.Common.Models;
using Desic.Infrastructure.Data.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Infrastructure.Data.Iso3166Countries;

public sealed class Iso3166CountriesSeeder(ApplicationDbContext context, CsvResourceReader csvResourceReader, ILogger<Iso3166CountriesSeeder> logger, TimeProvider timeProvider)
{
    private int _batchNumber;
    private readonly ApplicationDbContext _context = context;
    private readonly CsvResourceReader _csvResourceReader = csvResourceReader;
    private readonly ILogger<Iso3166CountriesSeeder> _logger = logger;
    private readonly TimeProvider _timeProvider = timeProvider;

    private const int DefaultBatchSize = 50;
    private const int LogEventId = LogEvents.SeedIso3166Countries;
    internal static readonly string CsvResourceName = $"{typeof(Iso3166CountriesSeeder).Namespace}.iso-3166-countries.csv";

    // the reference data is the embedded csv resource
    public Task<SeedResult> SeedAsync(IReadOnlyMinimalEntity by, SeedApplicationDatabaseMethod method, int? batchSize = null, CancellationToken cancellationToken = default)
        => SeedAsync(referenceData: _csvResourceReader.ReadAsync<Iso3166Country>(typeof(IAssemblyReference).Assembly, CsvResourceName, cancellationToken: cancellationToken), by: by, method: method, batchSize: batchSize, cancellationToken: cancellationToken);

    // internal so tests can supply the reference data
    internal async Task<SeedResult> SeedAsync(IAsyncEnumerable<Iso3166Country> referenceData, IReadOnlyMinimalEntity by, SeedApplicationDatabaseMethod method, int? batchSize = null, CancellationToken cancellationToken = default)
    {
        var result = new SeedResult();
        _batchNumber = 0;
        batchSize ??= DefaultBatchSize;

        _context.ChangeTracker.Clear(); // the ChangeTracker does not work properly with the ExecuteUpdateAsync calls below, so clear to make sure no existing tracked entities cause issues
        var query = _context.Iso3166Countries.IgnoreSoftDeleteFilter(); // soft deleted rows are included so they can be restored or kept deleted as needed
        var tableName = nameof(_context.Iso3166Countries);
        var any = await query.AnyAsync(cancellationToken);
        if (any && method != SeedApplicationDatabaseMethod.Full)
        {
            _logger.LogDebug(LogEventId, "Skipping {TableName} as it already has records", tableName);
            return result;
        }

        _logger.LogDebug(LogEventId, "Updating all records with IsBeingSeeded = true");
        await query.ExecuteUpdateAsync(c => c.SetProperty(p => p.IsBeingSeeded, p => true), cancellationToken);

        // the reference data is streamed and processed in batches so memory use and the number of database round trips stay bounded
        var batch = new List<Iso3166Country>(batchSize.Value);
        _logger.LogDebug(LogEventId, "Starting comparison of data to determine if any records need to be inserted or updated");
        await foreach (var item in referenceData.WithCancellation(cancellationToken))
        {
            ++result.ReferenceCount;
            batch.Add(item);
            if (batch.Count == batchSize)
            {
                await SeedBatch(batch: batch, query: query, by: by, result: result, cancellationToken: cancellationToken);
            }
        }
        if (batch.Count > 0) // for potential partial batch at end
        {
            await SeedBatch(batch: batch, query: query, by: by, result: result, cancellationToken: cancellationToken);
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

    private async Task SeedBatch(List<Iso3166Country> batch, IQueryable<Iso3166Country> query, IReadOnlyMinimalEntity by, SeedResult result, CancellationToken cancellationToken)
    {
        ++_batchNumber;
        var isoIds = batch.Select(x => x.IsoId).ToList();
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var existingByIsoId = await query.AsTracking().Where(x => isoIds.Contains(x.IsoId)).ToDictionaryAsync(x => x.IsoId, cancellationToken); // single query per batch
        foreach (var item in batch)
        {
            if (!existingByIsoId.TryGetValue(item.IsoId, out var countryExisting))
            {
                item.Id = _context.CreateSequentialGuid();
                item.IsBeingSeeded = false;
                item.SetCreatedAndModifiedBy(by, on: now);
                _context.Iso3166Countries.Add(item);
                ++result.Inserts;
            }
            else
            {
                countryExisting.IsBeingSeeded = false;
                if (!countryExisting.IsEquivalentTo(item) || countryExisting.IsDeleted) // referenced items that were previously soft deleted are restored
                {
                    countryExisting.UpdateFrom(item);
                    countryExisting.SetNotDeletedAndModifiedBy(by, on: now);
                    ++result.Updates;
                }
            }
        }
        _logger.LogDebug(LogEventId, "Saving changes for batch {BatchNumber}", _batchNumber);
        await _context.SaveChangesAsync(cancellationToken);
        _context.ChangeTracker.Clear(); // no reason to track any inserted/updated items once they are saved
        batch.Clear();
    }
}
