using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Desic.Infrastructure.Data;

internal static class DatabaseFacadeExtensions
{
    // for columns that must be compared exactly; null: the provider's default is used (already case-sensitive for e.g. sqlite and postgresql)
    // don't combine or compare such a column with other text in a query: SQL Server refuses to mix collations
    internal static string? CaseSensitiveCollation(this DatabaseFacade source)
    {
        return source.ProviderName switch
        {
            ProviderNames.MySql => "utf8mb4_bin",
            ProviderNames.MySqlPomelo => "utf8mb4_bin",
            ProviderNames.SqlServer => "Latin1_General_100_BIN2",
            _ => null,
        };
    }

    // for names that must be unique whatever their capitals; an unknown provider is an error, since its default could allow both "Alice" and "alice"
    // don't combine or compare such a column with other text in a query: SQL Server refuses to mix collations
    internal static string? CaseInsensitiveCollation(this DatabaseFacade source)
    {
        return source.ProviderName switch
        {
            ProviderNames.InMemory => null, // only used by unit tests, has no collations
            ProviderNames.Sqlite => "NOCASE", // only A to Z
            ProviderNames.SqlServer => "Latin1_General_100_CI_AS_KS_WS_SC",
            _ => throw new NotSupportedException($"No collation that ignores capitals is known for {source.ProviderName}"),
        };
    }

    // for all other text, which counts capitals; null: the provider's default is used (already case-sensitive for e.g. sqlite and postgresql)
    internal static string? TextCollation(this DatabaseFacade source) => source.IsSqlServer() ? "Latin1_General_100_CS_AS_KS_WS_SC" : null;

    internal static string DateTimeUtc(this DatabaseFacade source)
    {
        return source.ProviderName switch
        {
            ProviderNames.Cosmos => "GetCurrentDateTime()",
            ProviderNames.MySql => "UTC_TIMESTAMP()",
            ProviderNames.MySqlPomelo => "UTC_TIMESTAMP()",
            ProviderNames.Oracle => "CAST(SYS_EXTRACT_UTC(SYSTIMESTAMP) AS DATE)",
            ProviderNames.PostgreSQL => "now() at time zone 'utc'",
            ProviderNames.Sqlite => "DATETIME('now')",
            ProviderNames.SqlServer => "SYSUTCDATETIME()",
            _ => "SYSUTCDATETIME()",
        };
    }

    // follows the name of a table in a query, for a record that nobody may change until the transaction ends, also when that record doesn't exist yet
    // an unknown provider is an error, since a change could be saved after the mode of the system no longer allows it (see SystemModeInterceptor)
    internal static string LockUntilTransactionEndsHint(this DatabaseFacade source)
    {
        return source.ProviderName switch
        {
            ProviderNames.Sqlite => string.Empty, // only one transaction at a time can write, and the one of a save can from its start
            ProviderNames.SqlServer => " WITH (HOLDLOCK)",
            _ => throw new NotSupportedException($"No lock until the end of a transaction is known for {source.ProviderName}"),
        };
    }

    // a transaction that only one can have at a time for a name, e.g. of a record; another one waits for it, but with SQL Server not everything else that changes the same records
    // an unknown provider is an error, since without a lock two at once could both be saved
    internal static async Task<IDbContextTransaction> BeginExclusiveTransactionAsync(this DatabaseFacade source, string name, CancellationToken cancellationToken)
    {
        var lockSql = source.ProviderName switch
        {
            ProviderNames.Sqlite => null, // only one transaction at a time can write, and this one can from its start
            // sp_getapplock returns a negative number instead of giving an error, and its time limit has to be below the one of a command (30 seconds), otherwise the message never shows
            ProviderNames.SqlServer => """
                DECLARE @result int;
                EXEC @result = sp_getapplock @Resource = {0}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 25000;
                DECLARE @message nvarchar(400) = CONCAT('Another transaction with the lock ''', {0}, ''' is still running (sp_getapplock returned ', @result, ')');
                IF @result < 0 THROW 50000, @message, 1;
                """,
            _ => throw new NotSupportedException($"No lock for a transaction is known for {source.ProviderName}"),
        };
        var transaction = await source.BeginTransactionAsync(cancellationToken);
        try
        {
            if (lockSql != null) await source.ExecuteSqlRawAsync(lockSql, [name], cancellationToken);
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    // only one seeding at a time, otherwise two at once could add everything twice
    // a newer version can have updated the database while this one waited, and then seeding would remove what only that version knows
    internal static async Task<IDbContextTransaction> BeginSeedingTransactionAsync(this DatabaseFacade source, CancellationToken cancellationToken)
    {
        var transaction = await source.BeginExclusiveTransactionAsync("Seeding", cancellationToken);
        try
        {
            var unknown = (await source.GetAppliedMigrationsAsync(cancellationToken)).Except(source.GetMigrations(), StringComparer.OrdinalIgnoreCase).ToList();
            if (unknown.Count > 0) throw new InvalidOperationException($"Seeding stopped, because another version updated the database at the same time. This version doesn't have these migrations: {string.Join(", ", unknown)}");
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private static bool IsSqlite(this DatabaseFacade source) => source.ProviderName == ProviderNames.Sqlite;

    internal static bool IsSqlServer(this DatabaseFacade source) => source.ProviderName == ProviderNames.SqlServer;

    internal static bool SupportsSchemas(this DatabaseFacade source) => !source.IsSqlite();
}
