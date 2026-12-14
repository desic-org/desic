using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Extensions;
using Desic.Domain.EntityTypes;
using Desic.Domain.Iso3166Countries;
using Desic.Domain.Labels;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.Iso3166Countries;
using Desic.Infrastructure.Data.Resources;
using Desic.Shared.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;

namespace Desic.Infrastructure.Tests.Unit.Data.Iso3166Countries;

public class Iso3166CountriesSeederTests : ApplicationDbContextImSqliteDependencyTests
{
    private readonly Label _by = SystemLabels.System.ToEntity();
    private readonly DbSet<Iso3166Country> _dbSet;
    private readonly FakeLogger<Iso3166CountriesSeeder> _logger = new();
    private readonly Iso3166Country _seededEntity = EntityFromIndex(index: 1);

    private const int BatchSize = 5;
    private const int LogEventId = LogEvents.SeedIso3166Countries;
    private const string TableName = nameof(ApplicationDbContext.Iso3166Countries);
    private const int TotalReferencedEntities = BatchSize + 1; // one full batch and one partial

    public Iso3166CountriesSeederTests()
    {
        // these need to exist due to foreign key constraints
        _dbSet = DbContext.Iso3166Countries;
        _seededEntity.SetCreatedAndModifiedBy(_by, on: DateTime.UtcNow);
        DbContext.EntityTypes.AddRange(SystemEntityTypes.Label.ToEntity(), SystemEntityTypes.Iso3166Country.ToEntity());
        DbContext.Labels.Add(_by);
        DbContext.SaveChanges();
    }

    [Theory]
    [InlineData(SeedApplicationDatabaseMethod.Fast)]
    [InlineData(SeedApplicationDatabaseMethod.Full)]
    public async Task SeedAsync_SpecifiedSeedingMethodWithNoExistingEntities_AllReferencedEntitiesSeeded(SeedApplicationDatabaseMethod method)
    {
        // arrange
        await Setup();
        var expected = await ExpectedEntities(count: TotalReferencedEntities).ToListAsync(cancellationToken: TestContext.Current.CancellationToken);
        var seeder = new Iso3166CountriesSeeder(context: DbContext, logger: _logger, csvResourceReader: new CsvResourceReader(NullLogger<CsvResourceReader>.Instance), timeProvider: TimeProvider.System);

        // act
        var result = await seeder.SeedAsync(referenceData: ExpectedEntities(count: TotalReferencedEntities), by: _by, method: method, batchSize: BatchSize, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Seeded {TableName}", eventId: LogEventId).Should().BeTrue();
        result.Deletes.Should().Be(0);
        result.Inserts.Should().Be(expected.Count);
        result.ReferenceCount.Should().Be(expected.Count);
        result.Updates.Should().Be(0);
        _dbSet.AsEnumerable().Should().BeEquivalentTo(expected, o => o.Excluding(x => x.Id).Excluding(x => x.CreatedOn).Excluding(x => x.ModifiedOn));
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFastWithExistingEntity_SkipsSeeding()
    {
        // arrange
        // seed one so fast method should skip seeding altogether
        await Setup(seededEntity: _seededEntity);
        var seeder = new Iso3166CountriesSeeder(context: DbContext, logger: _logger, csvResourceReader: new CsvResourceReader(NullLogger<CsvResourceReader>.Instance), timeProvider: TimeProvider.System);

        // act
        var result = await seeder.SeedAsync(referenceData: ExpectedEntities(count: TotalReferencedEntities), by: _by, method: SeedApplicationDatabaseMethod.Fast, batchSize: BatchSize, cancellationToken: TestContext.Current.CancellationToken);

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
        var expected = await ExpectedEntities(count: TotalReferencedEntities).ToListAsync(cancellationToken: TestContext.Current.CancellationToken);
        var seeder = new Iso3166CountriesSeeder(context: DbContext, logger: _logger, csvResourceReader: new CsvResourceReader(NullLogger<CsvResourceReader>.Instance), timeProvider: TimeProvider.System);

        // act
        var result = await seeder.SeedAsync(referenceData: ExpectedEntities(count: TotalReferencedEntities), by: _by, method: SeedApplicationDatabaseMethod.Full, batchSize: BatchSize, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Seeded {TableName}", eventId: LogEventId).Should().BeTrue();
        result.Deletes.Should().Be(0);
        result.Inserts.Should().Be(expected.Count - 1);
        result.ReferenceCount.Should().Be(expected.Count);
        result.Updates.Should().Be(0);
        _dbSet.AsEnumerable().Should().BeEquivalentTo(expected, o => o.Excluding(x => x.Id).Excluding(x => x.CreatedOn).Excluding(x => x.ModifiedOn));
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFullWithExistingEntityThatNeedsToBeUpdated_PerformsUpdateAndAllOtherReferencedEntitiesSeeded()
    {
        // arrange
        // seed one that needs to be updated
        _seededEntity.Name = "NeedsToBeUpdated";
        await Setup(seededEntity: _seededEntity);
        var expected = await ExpectedEntities(count: TotalReferencedEntities).ToListAsync(cancellationToken: TestContext.Current.CancellationToken);
        var seeder = new Iso3166CountriesSeeder(context: DbContext, logger: _logger, csvResourceReader: new CsvResourceReader(NullLogger<CsvResourceReader>.Instance), timeProvider: TimeProvider.System);

        // act
        var result = await seeder.SeedAsync(referenceData: ExpectedEntities(count: TotalReferencedEntities), by: _by, method: SeedApplicationDatabaseMethod.Full, batchSize: BatchSize, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Seeded {TableName}", eventId: LogEventId).Should().BeTrue();
        result.Deletes.Should().Be(0);
        result.Inserts.Should().Be(expected.Count - 1);
        result.ReferenceCount.Should().Be(expected.Count);
        result.Updates.Should().Be(1);
        _dbSet.AsEnumerable().Should().BeEquivalentTo(expected, o => o.Excluding(x => x.Id).Excluding(x => x.CreatedOn).Excluding(x => x.ModifiedOn));
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFullWithExistingEntityThatNeedsToBeDeleted_PerformsDeleteAndAllOtherReferencedEntitiesSeeded()
    {
        // arrange
        // seed one that needs to be deleted
        var seededEntity = new Iso3166Country { Id = Guid.AllBitsSet, IsoId = -1, Alpha2 = "zz", Alpha3 = $"zzz", Name = "NeedsToBeDeleted" }; // nonexistent in expected entities: IsoId = -1
        seededEntity.SetCreatedAndModifiedBy(_by, on: DateTime.UtcNow);
        await Setup(seededEntity: seededEntity);
        var expected = await ExpectedEntities(count: TotalReferencedEntities).ToListAsync(cancellationToken: TestContext.Current.CancellationToken);
        var seeder = new Iso3166CountriesSeeder(context: DbContext, logger: _logger, csvResourceReader: new CsvResourceReader(NullLogger<CsvResourceReader>.Instance), timeProvider: TimeProvider.System);

        // act
        var result = await seeder.SeedAsync(referenceData: ExpectedEntities(count: TotalReferencedEntities), by: _by, method: SeedApplicationDatabaseMethod.Full, batchSize: BatchSize, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Seeded {TableName}", eventId: LogEventId).Should().BeTrue();
        result.Deletes.Should().Be(1);
        result.Inserts.Should().Be(expected.Count);
        result.ReferenceCount.Should().Be(expected.Count);
        result.Updates.Should().Be(0);
        _dbSet.Where(x => x.DeletedOn == null).AsEnumerable().Should().BeEquivalentTo(expected, o => o.Excluding(x => x.Id).Excluding(x => x.CreatedOn).Excluding(x => x.ModifiedOn));
        (await _dbSet.IgnoreSoftDeleteFilter().AnyAsync(x => x.IsBeingSeeded, TestContext.Current.CancellationToken)).Should().BeFalse(); // also not the deleted one
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFullWithSoftDeletedEntityThatIsNotReferenced_KeepsItsValues()
    {
        // arrange
        var deletedOn = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var seededEntity = new Iso3166Country { Id = Guid.AllBitsSet, IsoId = -1, Alpha2 = "zz", Alpha3 = "zzz", Name = "Deleted" }; // nonexistent in expected entities: IsoId = -1
        seededEntity.SetCreatedAndModifiedBy(_by, on: deletedOn);
        seededEntity.SetDeletedAndModifiedBy(_by, on: deletedOn);
        await Setup(seededEntity: seededEntity);
        var seeder = new Iso3166CountriesSeeder(context: DbContext, logger: _logger, csvResourceReader: new CsvResourceReader(NullLogger<CsvResourceReader>.Instance), timeProvider: TimeProvider.System);

        // act
        var result = await seeder.SeedAsync(referenceData: ExpectedEntities(count: TotalReferencedEntities), by: _by, method: SeedApplicationDatabaseMethod.Full, batchSize: BatchSize, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.Deletes.Should().Be(0);
        var country = await _dbSet.IgnoreSoftDeleteFilter().SingleAsync(x => x.IsoId == -1, TestContext.Current.CancellationToken);
        (country.DeletedOn, country.ModifiedOn).Should().Be((deletedOn, deletedOn));
        country.IsBeingSeeded.Should().BeFalse();
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFullWithExistingSoftDeletedEntityThatIsReferenced_RestoresAndAllOtherReferencedEntitiesSeeded()
    {
        // arrange
        // seed one that is soft deleted but otherwise equivalent to a referenced entity
        _seededEntity.SetDeletedAndModifiedBy(_by, on: DateTime.UtcNow);
        await Setup(seededEntity: _seededEntity);
        var expected = await ExpectedEntities(count: TotalReferencedEntities).ToListAsync(cancellationToken: TestContext.Current.CancellationToken);
        var seeder = new Iso3166CountriesSeeder(context: DbContext, logger: _logger, csvResourceReader: new CsvResourceReader(NullLogger<CsvResourceReader>.Instance), timeProvider: TimeProvider.System);

        // act
        var result = await seeder.SeedAsync(referenceData: ExpectedEntities(count: TotalReferencedEntities), by: _by, method: SeedApplicationDatabaseMethod.Full, batchSize: BatchSize, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Seeded {TableName}", eventId: LogEventId).Should().BeTrue();
        result.Deletes.Should().Be(0);
        result.Inserts.Should().Be(expected.Count - 1);
        result.ReferenceCount.Should().Be(expected.Count);
        result.Updates.Should().Be(1);
        _dbSet.IgnoreSoftDeleteFilter().AsEnumerable().Should().BeEquivalentTo(expected, o => o.Excluding(x => x.Id).Excluding(x => x.CreatedOn).Excluding(x => x.ModifiedOn));
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFastWithOnlySoftDeletedEntities_SkipsSeeding()
    {
        // arrange
        _seededEntity.SetDeletedAndModifiedBy(_by, on: DateTime.UtcNow);
        await Setup(seededEntity: _seededEntity);
        var seeder = new Iso3166CountriesSeeder(context: DbContext, logger: _logger, csvResourceReader: new CsvResourceReader(NullLogger<CsvResourceReader>.Instance), timeProvider: TimeProvider.System);

        // act
        var result = await seeder.SeedAsync(referenceData: ExpectedEntities(count: TotalReferencedEntities), by: _by, method: SeedApplicationDatabaseMethod.Fast, batchSize: BatchSize, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Skipping {TableName}", eventId: LogEventId).Should().BeTrue();
        result.Inserts.Should().Be(0);
        _dbSet.IgnoreSoftDeleteFilter().AsEnumerable().Should().ContainSingle();
    }

    private async IAsyncEnumerable<Iso3166Country> ExpectedEntities(int count)
    {
        for (var i = 1; i <= count; ++i)
        {
            var item = EntityFromIndex(index: i);
            item.SetCreatedAndModifiedBy(_by, on: DateTime.UtcNow);
            yield return item;
        }
    }

    private static Iso3166Country EntityFromIndex(int index) => new() { Id = index.ToGuid(), IsoId = index, Alpha2 = $"a{index}", Alpha3 = $"aa{index}", Name = $"Country{index}" };

    private async Task Setup(Iso3166Country? seededEntity = null)
    {
        if (seededEntity != null)
        {
            _dbSet.Add(seededEntity);
            await DbContext.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);
        }
    }
}
