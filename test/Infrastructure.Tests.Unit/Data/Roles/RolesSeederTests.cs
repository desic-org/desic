using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Extensions;
using Desic.Domain.EntityTypes;
using Desic.Domain.Roles;
using Desic.Infrastructure.Data.Roles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Desic.Infrastructure.Tests.Unit.Data.Roles;

public class RolesSeederTests : ApplicationDbContextImSqliteDependencyTests
{
    private readonly EntityType _by = SystemEntityTypes.EntityType.ToEntity();
    private readonly RolesSeeder _seeder;

    public RolesSeederTests()
    {
        DbContext.EntityTypes.Add(_by); // needs to exist due to foreign key constraints
        DbContext.SaveChanges();
        _seeder = new RolesSeeder(context: DbContext, logger: NullLogger<RolesSeeder>.Instance, timeProvider: TimeProvider.System);
    }

    [Fact]
    public async Task SeedAsync_OtherRoleExists_SystemRolesAddedAndOtherRoleKept()
    {
        // arrange
        var other = new Role { Id = Guid.AllBitsSet, Name = "Other" };
        other.SetCreatedAndModifiedBy(_by, on: DateTime.UtcNow);
        DbContext.Roles.Add(other);
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act
        var result = await _seeder.SeedAsync(by: _by, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.Inserts.Should().Be(SystemRoles.All().Count());
        var roles = await DbContext.Roles.WhereNotDeleted().ToListAsync(TestContext.Current.CancellationToken);
        roles.Select(x => (x.Id, x.Name)).Should().BeEquivalentTo([(other.Id, other.Name), .. SystemRoles.All().Select(x => (x.Id, x.Name))]);
        roles.Should().AllSatisfy(x => x.CreatedById.Should().Be(_by.Id));
    }

    [Fact]
    public async Task SeedAsync_Repeated_NothingAdded()
    {
        // arrange
        await _seeder.SeedAsync(by: _by, cancellationToken: TestContext.Current.CancellationToken);

        // act
        var result = await _seeder.SeedAsync(by: _by, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.Inserts.Should().Be(0);
        (await DbContext.Roles.WhereNotDeleted().CountAsync(TestContext.Current.CancellationToken)).Should().Be(SystemRoles.All().Count());
    }

    [Fact]
    public async Task SeedAsync_SystemRoleSoftDeleted_Restored()
    {
        // arrange
        var role = SystemRoles.Administrator.ToEntity();
        role.SetCreatedAndModifiedBy(_by, on: DateTime.UtcNow);
        role.SetDeletedBy(_by, on: DateTime.UtcNow);
        DbContext.Roles.Add(role);
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DbContext.ChangeTracker.Clear();

        // act
        var result = await _seeder.SeedAsync(by: _by, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.Updates.Should().Be(1);
        (await DbContext.Roles.WhereNotDeleted().AnyAsync(x => x.Id == role.Id, TestContext.Current.CancellationToken)).Should().BeTrue(); // deleted roles are excluded by default
    }
}
