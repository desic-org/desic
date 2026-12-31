using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Extensions;
using Desic.Domain.EntityTypes;
using Desic.Domain.Labels;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.Labels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Testing;

namespace Desic.Infrastructure.Tests.Unit.Data.Labels;

public class LabelsSeederTests : ApplicationDbContextImSqliteDependencyTests
{
    private readonly EntityType _by = SystemEntityTypes.EntityType.ToEntity(); // using this so no Labels need to be seeded that conflict with things being tested
    private readonly DbSet<Label> _dbSet;
    private readonly FakeLogger<LabelsSeeder> _logger = new();
    private readonly Label _seededEntity = SystemLabels.System.ToEntity();

    private const int LogEventId = LogEvents.SeedLabels;
    private const string TableName = nameof(ApplicationDbContext.Labels);

    public LabelsSeederTests()
    {
        // these need to exist due to foreign key constraints
        _dbSet = DbContext.Labels;
        DbContext.EntityTypes.AddRange(SystemEntityTypes.Label.ToEntity(), _by);
        DbContext.SaveChanges();

    }

    [Theory]
    [InlineData(SeedApplicationDatabaseMethod.Fast)]
    [InlineData(SeedApplicationDatabaseMethod.Full)]
    public async Task SeedAsync_SpecifiedSeedingMethodWithNoExistingEntities_AllReferencedEntitiesSeeded(SeedApplicationDatabaseMethod method)
    {
        // arrange
        await Setup();
        var expected = ExpectedEntities().ToList();
        var seeder = new LabelsSeeder(context: DbContext, logger: _logger, timeProvider: TimeProvider.System);

        // act
        var result = await seeder.SeedAsync(by: _by, method: method, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Seeded {TableName}", eventId: LogEventId).Should().BeTrue();
        result.Deletes.Should().Be(0);
        result.Inserts.Should().Be(expected.Count);
        result.ReferenceCount.Should().Be(expected.Count);
        result.Updates.Should().Be(0);
        _dbSet.WhereNotDeleted().AsEnumerable().Should().BeEquivalentTo(expected, o => o.Excluding(x => x.Id).Excluding(x => x.CreatedOn).Excluding(x => x.ModifiedOn));
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFastWithExistingEntity_SkipsSeeding()
    {
        // arrange
        // seed one so fast method should skip seeding altogether
        await Setup(seededEntity: _seededEntity);
        var seeder = new LabelsSeeder(context: DbContext, logger: _logger, timeProvider: TimeProvider.System);

        // act
        var result = await seeder.SeedAsync(by: _by, method: SeedApplicationDatabaseMethod.Fast, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Skipping {TableName} as it already has records$", eventId: LogEventId).Should().BeTrue();
        result.Deletes.Should().Be(0);
        result.Inserts.Should().Be(0);
        result.ReferenceCount.Should().Be(0);
        result.Updates.Should().Be(0);
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFullWithExistingEntityThatIsCorrect_AllOtherReferencedEntitiesSeeded()
    {
        // arrange
        // seed one that is already correct (i.e. does not need to be updated or deleted)
        await Setup(seededEntity: _seededEntity);
        var expected = ExpectedEntities().ToList();
        var seeder = new LabelsSeeder(context: DbContext, logger: _logger, timeProvider: TimeProvider.System);

        // act
        var result = await seeder.SeedAsync(by: _by, method: SeedApplicationDatabaseMethod.Full, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Seeded {TableName}", eventId: LogEventId).Should().BeTrue();
        result.Deletes.Should().Be(0);
        result.Inserts.Should().Be(expected.Count - 1);
        result.ReferenceCount.Should().Be(expected.Count);
        result.Updates.Should().Be(0);
        _dbSet.WhereNotDeleted().AsEnumerable().Should().BeEquivalentTo(expected, o => o.Excluding(x => x.Id).Excluding(x => x.CreatedOn).Excluding(x => x.ModifiedOn));
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFullWithExistingEntityThatNeedsToBeUpdated_PerformsUpdateAndAllOtherReferencedEntitiesSeeded()
    {
        // arrange
        // seed one that needs to be updated
        _seededEntity.Name = "NeedsToBeUpdated";
        await Setup(seededEntity: _seededEntity);
        var expected = ExpectedEntities().ToList();
        var seeder = new LabelsSeeder(context: DbContext, logger: _logger, timeProvider: TimeProvider.System);

        // act
        var result = await seeder.SeedAsync(by: _by, method: SeedApplicationDatabaseMethod.Full, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Seeded {TableName}", eventId: LogEventId).Should().BeTrue();
        result.Deletes.Should().Be(0);
        result.Inserts.Should().Be(expected.Count - 1);
        result.ReferenceCount.Should().Be(expected.Count);
        result.Updates.Should().Be(1);
        // note excluding ModifiedBy* properties because we are using a non-normal _by above (not a Label)
        _dbSet.WhereNotDeleted().AsEnumerable().Should().BeEquivalentTo(expected, o => o.Excluding(x => x.Id).Excluding(x => x.CreatedOn).Excluding(x => x.ModifiedOn).Excluding(x => x.ModifiedById).Excluding(x => x.ModifiedByName).Excluding(x => x.ModifiedByTypeId));
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFullWithExistingNonSeededEntity_DoesNotDeleteAndAllOtherReferencedEntitiesSeeded()
    {
        // arrange
        // seed one additional non-seeded entity that should not be deleted
        var seededEntity = new Label { Id = Guid.AllBitsSet, Name = "ShouldNotBeDeleted" }; // should not match any seeded entities due to Id value
        seededEntity.SetCreatedAndModifiedBy(_by, on: DateTime.UtcNow);
        await Setup(seededEntity: seededEntity);
        var expected = ExpectedEntities().ToList();
        expected.Add(seededEntity);
        var seeder = new LabelsSeeder(context: DbContext, logger: _logger, timeProvider: TimeProvider.System);

        // act
        var result = await seeder.SeedAsync(by: _by, method: SeedApplicationDatabaseMethod.Full, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Seeded {TableName}", eventId: LogEventId).Should().BeTrue();
        result.Deletes.Should().Be(0);
        result.Inserts.Should().Be(expected.Count - 1); // since we added one extra to expected
        result.ReferenceCount.Should().Be(expected.Count - 1); // since we added one extra to expected
        result.Updates.Should().Be(0);
        _dbSet.WhereNotDeleted().AsEnumerable().Should().BeEquivalentTo(expected, o => o.Excluding(x => x.Id).Excluding(x => x.CreatedOn).Excluding(x => x.ModifiedOn));
    }

    private static IEnumerable<Label> ExpectedEntities() => SystemLabels.AllAsEntities();

    private async Task Setup(Label? seededEntity = null)
    {
        if (seededEntity != null)
        {
            _dbSet.Add(seededEntity);
            await DbContext.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);
        }
    }

}
