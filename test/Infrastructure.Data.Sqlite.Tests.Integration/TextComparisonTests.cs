using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Iso3166Countries;
using Desic.Domain.People;
using Desic.Domain.Roles;
using Desic.Domain.Users;
using Desic.Testing.Integration;
using Desic.Testing.Integration.Db;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;

namespace Desic.Infrastructure.Data.Sqlite.Tests.Integration;

// Application.Tests.Integration has tests for the same, but it uses SQL Server by default, so these are the ones that notice it when a normal test run breaks on Sqlite
public sealed class TextComparisonTests : IAsyncLifetime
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
    public async Task OrderBy_RoleNames_CapitalsIgnored() // other text has all capitals first
    {
        string[] names = ["order-a", "Order-B", "order-c"];
        _context.Roles.AddRange(names.Select(NewRole));
        await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
        (await _context.Roles.WhereNotDeleted().Where(x => names.Contains(x.Name)).OrderBy(x => x.Name).Select(x => x.Name).ToListAsync(TestContext.Current.CancellationToken)).Should().Equal(names);
    }

    [Fact]
    public async Task ApplyFilter_NameContainsOtherCapitals_CountryFound() // Sqlite's own lower() only knows A to Z
    {
        var names = await _context.Iso3166Countries.WhereNotDeleted().ApplyFilter(new Iso3166CountriesFilter { NameContains = "åland" }).Select(x => x.Name).ToListAsync(TestContext.Current.CancellationToken);
        names.Should().Equal("Åland Islands");
    }

    [Fact]
    public async Task SaveChanges_RoleNamesWithOtherCapitals_UniqueConstraintException()
    {
        _context.Roles.AddRange(NewRole("capitals"), NewRole("Capitals"));
        await SaveChanges.Should().ThrowAsync<UniqueConstraintException>();
    }

    [Fact]
    public async Task SaveChanges_UsernamesWithOtherCapitals_UniqueConstraintException()
    {
        var (person1, person2) = (NewPerson(), NewPerson()); // so the username is the only violation
        _context.People.AddRange(person1, person2);
        _context.Users.AddRange(NewUser("capitals", person1), NewUser("Capitals", person2));
        await SaveChanges.Should().ThrowAsync<UniqueConstraintException>();
    }

    private Func<Task> SaveChanges => () => _context.SaveChangesAsync(TestContext.Current.CancellationToken);

    // the audit values are filled in by the AuditingInterceptor when saving
    private Person NewPerson() => new() { Id = _context.CreateSequentialGuid() };
    private Role NewRole(string name) => new() { Id = _context.CreateSequentialGuid(), Name = name };
    private User NewUser(string username, Person person) => new() { Id = _context.CreateSequentialGuid(), Username = username, PersonId = person.Id };
}
