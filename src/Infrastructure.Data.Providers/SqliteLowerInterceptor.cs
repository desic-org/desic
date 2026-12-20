using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;

namespace Desic.Infrastructure.Data.Providers;

// the lower() of Sqlite only changes A to Z, so a search that ignores capitals would never find e.g. "Åland"; this replaces it with the one of .NET for each connection
// never use lower() in an index: other Sqlite tools have their own version, and would damage the index
internal sealed class SqliteLowerInterceptor : DbConnectionInterceptor
{
    internal static readonly SqliteLowerInterceptor Instance = new();

    private SqliteLowerInterceptor() { }

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData) => ReplaceLower(connection);

    public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        ReplaceLower(connection);
        return Task.CompletedTask;
    }

    private static void ReplaceLower(DbConnection connection)
        => ((SqliteConnection)connection).CreateFunction("lower", (string? text) => text?.ToLowerInvariant(), isDeterministic: true);
}
