using AwesomeAssertions;
using Desic.Testing.Integration.Db;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;

namespace Desic.Infrastructure.Data.Sqlite.Tests.Integration;

// with three small migrations of its own, because going back halfway needs more than one; the tests of the DbUpdater use the real ones
public class RevertMigrationsTests
{
    private const string IdOne = "20000101000000_RevertOne";
    private const string IdThree = "20000103000000_RevertThree";
    private const string IdTwo = "20000102000000_RevertTwo";

    [Theory]
    [InlineData("0")]
    [InlineData("RevertOne", IdOne)]
    [InlineData("revertone", IdOne)]
    [InlineData(IdOne, IdOne)]
    [InlineData("RevertTwo", IdOne, IdTwo)]
    [InlineData("RevertThree", IdOne, IdTwo, IdThree)] // nothing to undo
    public async Task RevertAsync_AppliedMigration_OnlyLaterOnesAreUndone(string target, params string[] expected)
    {
        // arrange
        await using var database = new EmptyDatabaseSqlite();
        await database.InitializeAsync();
        await using var context = NewContext(database);
        await NewUpdater(context).UpdateAsync(migrate: true, seed: false, cancellationToken: TestContext.Current.CancellationToken);

        // act
        await NewUpdater(context).RevertAsync(target, TestContext.Current.CancellationToken);

        // assert
        (await GetApplied(context)).Should().Equal(expected);
        (await GetTables(context)).Should().Equal(expected.Select(x => x.Split('_')[1]).Order(StringComparer.Ordinal));

        // act: forward again
        await NewUpdater(context).UpdateAsync(migrate: true, seed: false, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        (await GetApplied(context)).Should().Equal(IdOne, IdTwo, IdThree);
    }

    [Theory]
    [InlineData("Unknown", "no migration 'Unknown'")]
    [InlineData("", "no migration ''")] // EF Core would apply every migration
    [InlineData("RevertThree", IdThree, IdThree)] // not applied yet
    [InlineData("RevertThree", IdTwo, IdTwo)] // an earlier one is missing
    [InlineData("RevertThree", $"{IdOne}, {IdTwo}, {IdThree}", IdOne, IdTwo, IdThree)]
    public async Task RevertAsync_WouldNotGoBack_FailsAndChangesNothing(string target, string message, params string[] missing)
    {
        // arrange
        await using var database = new EmptyDatabaseSqlite();
        await database.InitializeAsync();
        await using var context = NewContext(database);
        await NewUpdater(context).UpdateAsync(migrate: true, seed: false, cancellationToken: TestContext.Current.CancellationToken);
        foreach (var id in missing) await context.Database.ExecuteSqlAsync($"DELETE FROM __EFMigrationsHistory WHERE MigrationId = {id}", TestContext.Current.CancellationToken);
        var applied = await GetApplied(context);

        // act
        var act = () => NewUpdater(context).RevertAsync(target, TestContext.Current.CancellationToken);

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage($"Nothing was changed*{message}*");
        (await GetApplied(context)).Should().Equal(applied);
        (await GetTables(context)).Should().HaveCount(3);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("RevertOne")]
    public async Task RevertAsync_UnknownMigrationInDatabase_FailsAndChangesNothing(string target) // only the version that has it can undo it
    {
        // arrange
        const string newer = "99990101000000_Newer";
        await using var database = new EmptyDatabaseSqlite();
        await database.InitializeAsync();
        await using var context = NewContext(database);
        await NewUpdater(context).UpdateAsync(migrate: true, seed: false, cancellationToken: TestContext.Current.CancellationToken);
        await context.Database.ExecuteSqlAsync($"INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) VALUES ({newer}, '99.0.0')", TestContext.Current.CancellationToken);

        // act
        var act = () => NewUpdater(context).RevertAsync(target, TestContext.Current.CancellationToken);

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage($"Nothing was changed*{newer}");
        (await GetApplied(context)).Should().Equal(IdOne, IdTwo, IdThree, newer);
        (await GetTables(context)).Should().HaveCount(3);
    }

    [Fact]
    public async Task RevertAsync_DatabaseDoesNotExist_FailsAndDoesNotCreateIt()
    {
        // arrange
        await using var database = new EmptyDatabaseSqlite();
        await database.InitializeAsync();
        await using var context = NewContext(database);
        File.Delete(database.DatabaseFilePath);

        // act
        var act = () => NewUpdater(context).RevertAsync("0", TestContext.Current.CancellationToken);

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*the database doesn't exist");
        File.Exists(database.DatabaseFilePath).Should().BeFalse();
    }

    private static ApplicationDbContext NewContext(EmptyDatabaseSqlite database)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(database.GetConnectionString(), x => x.MigrationsAssembly(typeof(RevertMigrationsTests).Assembly)).Options);

    private static ApplicationDatabaseUpdater NewUpdater(ApplicationDbContext context) => new(context, NullLogger<ApplicationDatabaseUpdater>.Instance, seeder: null!); // nothing here seeds

    private static async Task<List<string>> GetApplied(ApplicationDbContext context) => [.. await context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken)];

    private static Task<List<string>> GetTables(ApplicationDbContext context)
        => context.Database.SqlQuery<string>($"SELECT name AS Value FROM sqlite_master WHERE type = 'table' AND name LIKE 'Revert%' ORDER BY name").ToListAsync(TestContext.Current.CancellationToken);

    [DbContext(typeof(ApplicationDbContext))]
    [Migration(IdOne)]
    private sealed class RevertOne : TableMigration;

    [DbContext(typeof(ApplicationDbContext))]
    [Migration(IdTwo)]
    private sealed class RevertTwo : TableMigration;

    [DbContext(typeof(ApplicationDbContext))]
    [Migration(IdThree)]
    private sealed class RevertThree : TableMigration;

    private abstract class TableMigration : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql($"CREATE TABLE {GetType().Name} (Id INTEGER NOT NULL)");

        protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(GetType().Name);
    }
}
