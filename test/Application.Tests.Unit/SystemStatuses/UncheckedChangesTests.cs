using AwesomeAssertions;

namespace Desic.Application.Tests.Unit.SystemStatuses;

public class UncheckedChangesTests
{
    // the mode of the system is only checked when something is saved with SaveChanges (SystemModeInterceptor of Infrastructure); everything here skips the check, and would also change something while the system is read-only or down
    // so when this test fails, use SaveChanges instead if possible; otherwise read the mode in the same transaction before the change, as the interceptor does, with the same lock (LockUntilTransactionEndsHint), and only then add it here
    // migrating and seeding work in every mode, so they need nothing
    // it doesn't notice a use that moves to another place in the same file, or a library that opens its own connection
    [Fact]
    public void ChangesWithoutSaveChanges_InSourceCode_OnlyWhereTheModeDoesNotMatter()
    {
        var uses = SourceCode.CountUses(@"\b(ExecuteUpdate|ExecuteDelete|ExecuteSql|ExecuteSqlRaw|ExecuteSqlInterpolated|ExecuteNonQuery)(Async)?\(|\b(SqlQuery|FromSql)(Raw|Interpolated)?[<(]|\b(CreateCommand|EnlistTransaction)\(|\bnew (Sql|Sqlite)(Command|BulkCopy)\b|\bnew TransactionScope\b");

        uses.Should().BeEquivalentTo(new Dictionary<string, int>
        {
            ["Infrastructure/Data/Interceptors/SystemModeInterceptor.cs"] = 1, // the check itself, which only reads
            // the database and its users, before and after migrating
            ["Infrastructure.Data.SqlServer/ApplicationDatabaseInitializer.cs"] = 3,
            // seeding
            ["Infrastructure/Data/DatabaseFacadeExtensions.cs"] = 1, // only a lock
            ["Infrastructure/Data/EntityTypes/EntityTypesSeeder.cs"] = 1,
            ["Infrastructure/Data/IanaTimeZones/IanaTimeZonesSeeder.cs"] = 3,
            ["Infrastructure/Data/Iso3166Countries/Iso3166CountriesSeeder.cs"] = 3,
        });
    }
}
