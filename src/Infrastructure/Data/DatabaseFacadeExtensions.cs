using Microsoft.EntityFrameworkCore.Infrastructure;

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

    private static bool IsSqlite(this DatabaseFacade source) => source.ProviderName == ProviderNames.Sqlite;

    internal static bool IsSqlServer(this DatabaseFacade source) => source.ProviderName == ProviderNames.SqlServer;

    internal static bool SupportsSchemas(this DatabaseFacade source) => !source.IsSqlite();
}
