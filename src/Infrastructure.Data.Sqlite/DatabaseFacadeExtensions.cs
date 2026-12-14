using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging;
using System.Data.Common;

namespace Desic.Infrastructure.Data.Sqlite;

public static class DatabaseFacadeExtensions
{
    // works around a bug in EF Core: after seeding failed its lock can remain, and every later migration then waits forever
    // see "Migrations lock" in README.md, also for how to find out whether EF Core fixed it and this can be removed
    // only call this after migrating failed, and not while another process can be migrating the database
    public static async Task ReleaseMigrationsLockAsync(this DatabaseFacade database, ILogger logger)
    {
        try
        {
            if (!await database.CanConnectAsync()) return; // the DELETE would create a database that doesn't exist
            await database.ExecuteSqlRawAsync("""DELETE FROM "__EFMigrationsLock";""");
        }
        catch (DbException ex) // e.g. migrating failed before the table was created; the caller reports why migrating failed
        {
            logger.LogDebug(ex, "The migrations lock could not be released");
        }
    }
}
