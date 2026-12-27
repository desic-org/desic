using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Desic.Infrastructure.Data;

// brings the application database up to date: creates it with its users (only SQL Server), applies the migrations of this version, gives the api access, and seeds
// the DbUpdater and the databases of the tests both use it, so that they do the same in the same order
public sealed class ApplicationDatabaseUpdater(ApplicationDbContext context, ILogger<ApplicationDatabaseUpdater> logger, ApplicationDatabaseSeeder seeder, IApplicationDatabaseInitializer? initializer = null)
{
    private readonly ApplicationDbContext _context = context;
    private readonly IApplicationDatabaseInitializer? _initializer = initializer;
    private readonly ILogger<ApplicationDatabaseUpdater> _logger = logger;
    private readonly ApplicationDatabaseSeeder _seeder = seeder;

    public async Task UpdateAsync(bool migrate, bool seed, CancellationToken cancellationToken = default)
    {
        if (_initializer != null) await _initializer.InitializeAsync(cancellationToken); // first, because the user that looks at the migrations can need a new password
        if (!migrate && !seed) return;

        var (_, unknown, missing) = await GetMigrationsAsync(cancellationToken);

        // a database of another version must not change: seeding would remove what this version doesn't know
        if (unknown.Count > 0 && missing.Count > 0)
        {
            throw new InvalidOperationException($"Nothing was changed, because the database belongs to a different version: it has migrations that this version doesn't have ({string.Join(", ", unknown)}), and lacks others that this version does have ({string.Join(", ", missing)})");
        }
        if (unknown.Count > 0)
        {
            _logger.LogWarning("Nothing was changed, because the database is newer than this version, which doesn't have these migrations: {UnknownMigrations}", string.Join(", ", unknown));
            return;
        }

        if (migrate)
        {
            await _context.Database.MigrateAsync(cancellationToken);
            if (_initializer != null) await _initializer.GrantAccessAsync(cancellationToken);
        }
        else if (seed && missing.Count > 0)
        {
            throw new InvalidOperationException($"Nothing was seeded, because the database lacks these migrations: {string.Join(", ", missing)}");
        }

        if (seed) await _seeder.SeedAsync(cancellationToken);
    }

    // undoes every migration after the target: the name or id of one, or 0 to undo all of them
    // this deletes what was saved in their tables and columns, so it only runs when someone asks for it, and never goes forward
    public async Task RevertAsync(string targetMigration, CancellationToken cancellationToken = default)
    {
        // check everything first: EF Core only notices a wrong name after taking its lock, which then stays behind in Sqlite
        var target = targetMigration == Migration.InitialDatabase
            ? targetMigration
            : _context.GetService<IMigrationsAssembly>().FindMigrationId(targetMigration) ?? throw new InvalidOperationException($"Nothing was changed, because this version has no migration '{targetMigration}'");
        if (!await _context.GetService<IRelationalDatabaseCreator>().ExistsAsync(cancellationToken)) throw new InvalidOperationException("Nothing was changed, because the database doesn't exist"); // EF Core would create it

        var (applied, unknown, missing) = await GetMigrationsAsync(cancellationToken);
        if (unknown.Count > 0)
        {
            throw new InvalidOperationException($"Nothing was changed, because the database has migrations that this version doesn't have, so only the version that has them can undo them: {string.Join(", ", unknown)}");
        }
        var missingBeforeTarget = missing.Where(x => !IsAfterTarget(x)).ToList();
        if (missingBeforeTarget.Count > 0)
        {
            throw new InvalidOperationException($"Nothing was changed, because the database lacks these migrations, so it can't go back to '{target}': {string.Join(", ", missingBeforeTarget)}"); // EF Core would apply them
        }

        var undone = applied.Where(IsAfterTarget).OrderDescending(StringComparer.OrdinalIgnoreCase).ToList();
        if (undone.Count == 0)
        {
            _logger.LogInformation("Nothing to undo, because the database has no migration after '{TargetMigration}'", target);
            return;
        }
        _logger.LogWarning("Undoing these migrations, which deletes everything that was saved in their tables and columns: {Migrations}", string.Join(", ", undone));
        await _context.Database.MigrateAsync(target, cancellationToken);

        bool IsAfterTarget(string id) => string.Compare(id, target, StringComparison.OrdinalIgnoreCase) > 0; // every id is after 0
    }

    private async Task<(List<string> Applied, List<string> Unknown, List<string> Missing)> GetMigrationsAsync(CancellationToken cancellationToken)
    {
        var known = _context.Database.GetMigrations().ToList();
        var applied = (await _context.Database.GetAppliedMigrationsAsync(cancellationToken)).ToList();
        return (applied, applied.Except(known, StringComparer.OrdinalIgnoreCase).ToList(), known.Except(applied, StringComparer.OrdinalIgnoreCase).ToList());
    }
}
