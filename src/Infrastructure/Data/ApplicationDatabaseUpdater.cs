using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Infrastructure.Data;

// brings the application database up to date: applies the migrations of this version, and then seeds
// the DbUpdater and the databases of the tests both use it, so that they do the same in the same order
public sealed class ApplicationDatabaseUpdater(ApplicationDbContext context, ILogger<ApplicationDatabaseUpdater> logger, ApplicationDatabaseSeeder seeder)
{
    private readonly ApplicationDbContext _context = context;
    private readonly ILogger<ApplicationDatabaseUpdater> _logger = logger;
    private readonly ApplicationDatabaseSeeder _seeder = seeder;

    public async Task UpdateAsync(bool migrate, bool seed, CancellationToken cancellationToken = default)
    {
        var known = _context.Database.GetMigrations().ToList();
        var applied = (await _context.Database.GetAppliedMigrationsAsync(cancellationToken)).ToList();
        var unknown = applied.Except(known, StringComparer.OrdinalIgnoreCase).ToList();
        var missing = known.Except(applied, StringComparer.OrdinalIgnoreCase).ToList();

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
        }
        else if (seed && missing.Count > 0)
        {
            throw new InvalidOperationException($"Nothing was seeded, because the database lacks these migrations: {string.Join(", ", missing)}");
        }

        if (seed) await _seeder.SeedAsync(cancellationToken);
    }
}
