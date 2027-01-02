using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Roles;
using Desic.Domain.Labels;
using Desic.Domain.Roles;
using Desic.Testing.Integration;
using Desic.Testing.Integration.Db;
using Microsoft.EntityFrameworkCore;

namespace Desic.Infrastructure.Data.Sqlite.Tests.Integration;

// Sqlite stores a date as text without the zeros at the end, so this checks that comparing those texts is the same as comparing the dates
// Application.Tests.Integration has a test for the same, but it uses SQL Server by default
public sealed class DateComparisonTests : IAsyncLifetime
{
    private readonly ApplicationDbContextFactory _factory = new();
    private readonly EmptyDatabaseSqlite _database = new();
    private ApplicationDbContext _context = null!; // set by InitializeAsync

    public async ValueTask InitializeAsync()
    {
        await _database.InitializeAsync();
        string[] args = ["--connection", _database.GetConnectionString(), "--environment", Constants.TestEnvironmentName];
        await MigrationAndSeedingTests.Update(args);
        _context = _factory.CreateDbContext(args);
    }

    public async ValueTask DisposeAsync()
    {
        await _context.DisposeAsync();
        await _database.DisposeAsync();
        _factory.Dispose();
    }

    [Fact]
    public async Task ApplyFilter_DatesOnTheBoundary_Included()
    {
        // arrange: dates that differ as little as possible, with another number of decimals
        var start = new DateTime(2026, 12, 9, 15, 5, 0, DateTimeKind.Utc);
        DateTime[] dates = [start.AddTicks(-1), start, start.AddTicks(1), start.AddMilliseconds(490), start.AddMilliseconds(500), start.AddMilliseconds(500).AddTicks(1), start.AddSeconds(1).AddTicks(-1), start.AddSeconds(1)];
        var by = SystemLabels.System;
        _context.Roles.AddRange(dates.Select((x, i) => new Role { Id = Guid.CreateVersion7(), Name = $"boundary-{i}", CreatedById = by.Id, CreatedByTypeId = by.SystemEntityType.Id, CreatedOn = x, ModifiedById = by.Id, ModifiedByTypeId = by.SystemEntityType.Id, ModifiedOn = x }));
        await _context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act and assert
        foreach (var date in dates)
        {
            (await List(new RolesFilter { NameContains = "boundary-", CreatedOnMin = date })).Should().Equal(dates.Where(x => x >= date), because: $"{date:O}");
            (await List(new RolesFilter { NameContains = "boundary-", CreatedOnMax = date })).Should().Equal(dates.Where(x => x <= date), because: $"{date:O}");
            (await List(new RolesFilter { NameContains = "boundary-", ModifiedOnMin = date, ModifiedOnMax = date })).Should().Equal([date], because: $"{date:O}");
        }
    }

    private async Task<List<DateTime>> List(RolesFilter filter) => await _context.Roles.WhereNotDeleted().ApplyFilter(filter).OrderBy(x => x.CreatedOn).Select(x => x.CreatedOn).ToListAsync(TestContext.Current.CancellationToken);
}
