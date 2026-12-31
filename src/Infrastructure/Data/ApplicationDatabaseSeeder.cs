using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Extensions;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;
using Desic.Domain.Labels;
using Desic.Domain.Processes;
using Desic.Infrastructure.Data.EntityTypes;
using Desic.Infrastructure.Data.IanaTimeZones;
using Desic.Infrastructure.Data.Iso3166Countries;
using Desic.Infrastructure.Data.Labels;
using Desic.Infrastructure.Data.Roles;
using Desic.Infrastructure.Data.UserRoles;
using Desic.Shared.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Desic.Infrastructure.Data;

// seeds the application database (reference data and, if enabled, test data); run by the ApplicationDatabaseUpdater, which checks that the database has the migrations of this version
public sealed class ApplicationDatabaseSeeder(AdministratorSeeder administratorSeeder, ApplicationDbContext context, EntityTypesSeeder entityTypesSeeder, IanaTimeZonesSeeder ianaTimeZonesSeeder, Iso3166CountriesSeeder iso3166CountriesSeeder, LabelsSeeder labelsSeeder, ILogger<ApplicationDatabaseSeeder> logger, RolesSeeder rolesSeeder, IOptions<SeedApplicationDatabaseOptions> seedingOptions, TimeProvider timeProvider, IApplicationDatabaseTestDataSeeder? testDataSeeder = null)
{
    private readonly AdministratorSeeder _administratorSeeder = administratorSeeder;
    private readonly ApplicationDbContext _context = context;
    private readonly EntityTypesSeeder _entityTypesSeeder = entityTypesSeeder;
    private readonly IanaTimeZonesSeeder _ianaTimeZonesSeeder = ianaTimeZonesSeeder;
    private readonly Iso3166CountriesSeeder _iso3166CountriesSeeder = iso3166CountriesSeeder;
    private readonly LabelsSeeder _labelsSeeder = labelsSeeder;
    private readonly ILogger<ApplicationDatabaseSeeder> _logger = logger;
    private readonly SeedApplicationDatabaseOptions _options = seedingOptions.Value;
    private readonly RolesSeeder _rolesSeeder = rolesSeeder;
    private readonly IApplicationDatabaseTestDataSeeder? _testDataSeeder = testDataSeeder;
    private readonly TimeProvider _timeProvider = timeProvider;

    internal const SeedApplicationDatabaseMethod DefaultSeedingMethod = SeedApplicationDatabaseMethod.Fast;

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var options = _options;

        // a table's method falls back to its parent section's method (test users: Test.Method), then the top level Method, then DefaultSeedingMethod
        var defaultMethod = options.Method ?? DefaultSeedingMethod;
        var processPersisted = false;
        var process = CreateProcessUnpersisted();
        try
        {
            // two transactions, so that a failed seeding leaves nothing but the failed process: that refers to the entity types and labels, so with only one it could never be saved in a new database
            // ordering is important due to potential entity dependencies
            await using (var transaction = await _context.Database.BeginSeedingTransactionAsync(cancellationToken))
            {
                await SeedEntityTypes(options: options.EntityTypes, defaultMethod: defaultMethod, cancellationToken: cancellationToken);
                await SeedLabels(options: options.Labels, defaultMethod: defaultMethod, cancellationToken: cancellationToken);
                // note that the Process entity type and System label must be seeded before the process entity can safely be persisted due to foreign key constraints
                await PersistProcess(process: process, cancellationToken: cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            processPersisted = true;

            await using (var transaction = await _context.Database.BeginSeedingTransactionAsync(cancellationToken))
            {
                await _rolesSeeder.SeedAsync(by: process, cancellationToken: cancellationToken);
                await SeedIso3166Countries(options: options.Iso3166Countries, defaultMethod: defaultMethod, by: process, cancellationToken: cancellationToken);
                await SeedIanaTimeZones(options: options.IanaTimeZones, defaultMethod: defaultMethod, by: process, cancellationToken: cancellationToken); // after the countries they refer to

                // test data
                await SeedTestData(options: options.Test, defaultMethod: defaultMethod, by: process, cancellationToken: cancellationToken);

                // after the test data, because the fast method only adds the test users while there are no users yet
                await _administratorSeeder.SeedAsync(options: options.Administrator, by: process, cancellationToken: cancellationToken);

                await CompleteProcess(process: process, cancellationToken: cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
        }
        catch (Exception ex)
        {
            try
            {
                await FailProcess(process: process, message: ex.Message, processPersisted: processPersisted, cancellationToken: CancellationToken.None); // also when the seeding was stopped
            }
            catch { /* nothing => rethrow original exception not this one */ }
            throw;
        }
    }

    private DateTime UtcNow() => _timeProvider.GetUtcNow().UtcDateTime;

    private Process CreateProcessUnpersisted()
    {
        var now = UtcNow();
        var by = new Process
        {
            Id = _context.CreateSequentialGuid(),
            Name = $"Seed Application Database - {now:yyyyMMddHHmmss}",
            StartedOn = now,
        };
        by.SetCreatedAndModifiedBy(by: SystemLabels.System, on: now);
        return by;
    }

    private async Task PersistProcess(Process process, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Creating process: id = {ProcessId}; name = {ProcessName}", process.Id, process.Name);
        _context.Processes.Add(process);
        await _context.SaveChangesAsync(cancellationToken: cancellationToken);
    }

    private async Task CompleteProcess(Process process, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Completing process: id = {ProcessId}; name = {ProcessName}", process.Id, process.Name);
        _context.Processes.Attach(process); // _context.ChangeTracker.Clear() has likely been called since process was created
        process.CompletedOn = UtcNow();
        await _context.SaveChangesAsync(cancellationToken: cancellationToken);
    }

    private async Task FailProcess(Process process, string? message, bool processPersisted, CancellationToken cancellationToken)
    {
        // discard the failed unit of work (e.g. entities added by a seeder whose save failed) so it isn't retried by the save below
        _context.ChangeTracker.Clear();
        if (!await _context.EntityTypes.AnyAsync(x => x.Id == SystemEntityTypes.Process.Id, cancellationToken: cancellationToken)
            || !await _context.Labels.IncludingDeletedUnchecked().AnyAsync(x => x.Id == SystemLabels.System.Id, cancellationToken: cancellationToken))
        {
            _logger.LogDebug("Unable to persist failed process due to nonexistent required seed dependencies");
            return;
        }
        _logger.LogDebug("Failing process: id = {ProcessId}; name = {ProcessName}", process.Id, process.Name);
        if (processPersisted) _context.Processes.Attach(process); // no longer tracked (see the ChangeTracker.Clear() above)
        else _context.Processes.Add(process);
        process.CompletedOn = null; // already set when only the commit failed
        process.FailedOn = UtcNow();
        process.Message = message.Left(Process.MaxLengthMessage);
        await _context.SaveChangesAsync(cancellationToken: cancellationToken);
    }

    private async Task SeedEntityTypes(SeedApplicationDatabaseEntityTypesOptions? options, SeedApplicationDatabaseMethod defaultMethod, CancellationToken cancellationToken)
    {
        if (!(options?.Enabled ?? true))
        {
            _logger.LogDebug("Seeding {TableName} is not enabled", nameof(_context.EntityTypes));
            return;
        }

        await _entityTypesSeeder.SeedAsync(method: options?.Method ?? defaultMethod, cancellationToken: cancellationToken);
    }

    private async Task SeedLabels(SeedApplicationDatabaseLabelsOptions? options, SeedApplicationDatabaseMethod defaultMethod, CancellationToken cancellationToken)
    {
        if (!(options?.Enabled ?? true))
        {
            _logger.LogDebug("Seeding {TableName} is not enabled", nameof(_context.Labels));
            return;
        }

        await _labelsSeeder.SeedAsync(by: SystemLabels.System, method: options?.Method ?? defaultMethod, cancellationToken: cancellationToken);
    }

    private async Task SeedIso3166Countries(SeedApplicationDatabaseIso3166CountriesOptions? options, SeedApplicationDatabaseMethod defaultMethod, IReadOnlyMinimalEntity by, CancellationToken cancellationToken)
    {
        if (!(options?.Enabled ?? true))
        {
            _logger.LogDebug("Seeding {TableName} is not enabled", nameof(_context.Iso3166Countries));
            return;
        }

        await _iso3166CountriesSeeder.SeedAsync(by: by, method: options?.Method ?? defaultMethod, cancellationToken: cancellationToken);
    }

    private async Task SeedIanaTimeZones(SeedApplicationDatabaseIanaTimeZonesOptions? options, SeedApplicationDatabaseMethod defaultMethod, IReadOnlyMinimalEntity by, CancellationToken cancellationToken)
    {
        if (!(options?.Enabled ?? true))
        {
            _logger.LogDebug("Seeding {TableName} is not enabled", nameof(_context.IanaTimeZones));
            return;
        }

        await _ianaTimeZonesSeeder.SeedAsync(by: by, method: options?.Method ?? defaultMethod, cancellationToken: cancellationToken);
    }

    private async Task SeedTestData(SeedApplicationDatabaseTestOptions? options, SeedApplicationDatabaseMethod defaultMethod, IReadOnlyMinimalEntity by, CancellationToken cancellationToken)
    {
        if (!(options?.Enabled ?? false)) // unlike others if not explicitly configured seeding of test data defaults to false
        {
            _logger.LogDebug("Seeding test data is not enabled");
            return;
        }

        // the test data seeder lives outside the production assemblies (Infrastructure.Data.TestData), so a host can enable test data without
        // having it; fail rather than silently seed nothing
        if (_testDataSeeder is null) throw new InvalidOperationException(ExceptionMessageTestDataSeederNotRegistered);

        _logger.LogDebug("Starting seeding of test data");
        await _testDataSeeder.SeedAsync(options: options, defaultMethod: options.Method ?? defaultMethod, by: by, cancellationToken: cancellationToken);
        _logger.LogDebug("Completed seeding of test data");
    }

    internal const string ExceptionMessageTestDataSeederNotRegistered = $"Seeding test data is enabled, but no {nameof(IApplicationDatabaseTestDataSeeder)} is registered (see Infrastructure.Data.TestData)";
}
