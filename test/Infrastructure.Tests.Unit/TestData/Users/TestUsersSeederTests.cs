using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Extensions;
using Desic.Domain.EntityTypes;
using Desic.Domain.Labels;
using Desic.Domain.People;
using Desic.Domain.Users;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.TestData.People;
using Desic.Infrastructure.Data.TestData.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Testing;

namespace Desic.Infrastructure.Tests.Unit.TestData.Users;

public class TestUsersSeederTests : ApplicationDbContextImSqliteDependencyTests
{
    private readonly Label _by = SystemLabels.System.ToEntity();
    private readonly DbSet<User> _dbSet;
    private readonly List<User> _expectedEntities;
    private readonly FakeLogger<TestUsersSeeder> _logger = new();
    private readonly User _seededEntity;

    private const int LogEventId = LogEvents.SeedTestUsers;
    private const string TableName = nameof(ApplicationDbContext.Users);
    private const int TotalReferencedEntities = 10;

    public TestUsersSeederTests()
    {
        // these need to exist due to foreign key constraints
        _dbSet = DbContext.Users;
        _expectedEntities = ExpectedEntities().GetAwaiter().GetResult();
        _seededEntity = EntityFromIndex(index: 0);
        DbContext.EntityTypes.AddRange(SystemEntityTypes.Label.ToEntity(), SystemEntityTypes.User.ToEntity());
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
        var seeder = new TestUsersSeeder(context: DbContext, logger: _logger);

        // act
        var result = await seeder.SeedAsync(by: _by, method: method, count: TotalReferencedEntities, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Seeded {TableName}", eventId: LogEventId).Should().BeTrue();
        result.Deletes.Should().Be(0);
        result.Inserts.Should().Be(_expectedEntities.Count);
        result.ReferenceCount.Should().Be(_expectedEntities.Count);
        result.Updates.Should().Be(0);
        _dbSet.IncludingDeletedUnchecked().AsEnumerable().Should().BeEquivalentTo(_expectedEntities, o => o.Excluding(x => x.Id).Excluding(x => x.CreatedOn).Excluding(x => x.ModifiedOn));
        await AssertEveryUserHasItsPerson();
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFastWithExistingEntity_SkipsSeeding()
    {
        // arrange
        // seed one so fast method should skip seeding altogether
        await Setup(seededEntity: _seededEntity);
        var seeder = new TestUsersSeeder(context: DbContext, logger: _logger);

        // act
        var result = await seeder.SeedAsync(by: _by, method: SeedApplicationDatabaseMethod.Fast, count: TotalReferencedEntities, cancellationToken: TestContext.Current.CancellationToken);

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
        var seeder = new TestUsersSeeder(context: DbContext, logger: _logger);

        // act
        var result = await seeder.SeedAsync(by: _by, method: SeedApplicationDatabaseMethod.Full, count: TotalReferencedEntities, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Seeded {TableName}", eventId: LogEventId).Should().BeTrue();
        result.Deletes.Should().Be(0);
        result.Inserts.Should().Be(_expectedEntities.Count - 1);
        result.ReferenceCount.Should().Be(_expectedEntities.Count);
        result.Updates.Should().Be(0);
        _dbSet.IncludingDeletedUnchecked().AsEnumerable().Should().BeEquivalentTo(_expectedEntities);
        await AssertEveryUserHasItsPerson();
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFullWithExistingEntityThatHasBeenUpdated_DoesNotUpdateAndAllOtherReferencedEntitiesSeeded()
    {
        // arrange
        // seed one that has been updated outside of seeding - it should not be updated by seeding
        _seededEntity.Username = "username-updated";
        await Setup(seededEntity: _seededEntity);
        var seeder = new TestUsersSeeder(context: DbContext, logger: _logger);

        // act
        var result = await seeder.SeedAsync(by: _by, method: SeedApplicationDatabaseMethod.Full, count: TotalReferencedEntities, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Seeded {TableName}", eventId: LogEventId).Should().BeTrue();
        result.Deletes.Should().Be(0);
        result.Inserts.Should().Be(_expectedEntities.Count - 1);
        result.ReferenceCount.Should().Be(_expectedEntities.Count);
        result.Updates.Should().Be(0);
        _dbSet.IncludingDeletedUnchecked().AsEnumerable().Should().BeEquivalentTo(_expectedEntities); // _expectedEntities[0] is the updated entity
        await AssertEveryUserHasItsPerson();
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFullWithExistingNonSeededEntity_DoesNotDeleteAndAllOtherReferencedEntitiesSeeded()
    {
        // arrange
        // seed one additional non-system entity that should not be deleted
        var seededPerson = new Person { Id = Guid.AllBitsSet };
        seededPerson.SetCreatedAndModifiedBy(_by, on: DateTime.UtcNow);
        var seededEntity = new User { Id = Guid.AllBitsSet, Username = "username-extra", PersonId = seededPerson.Id }; // should not match any system entities due to Id and Username values
        seededEntity.SetCreatedAndModifiedBy(_by, on: DateTime.UtcNow);
        await Setup(seededEntity: seededEntity, seededPerson: seededPerson);
        _expectedEntities.Add(seededEntity);
        var seeder = new TestUsersSeeder(context: DbContext, logger: _logger);

        // act
        var result = await seeder.SeedAsync(by: _by, method: SeedApplicationDatabaseMethod.Full, count: TotalReferencedEntities, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        _logger.LogMessageExists($"^Seeded {TableName}", eventId: LogEventId).Should().BeTrue();
        result.Deletes.Should().Be(0);
        result.Inserts.Should().Be(_expectedEntities.Count - 1); // since we added one extra to expected
        result.ReferenceCount.Should().Be(_expectedEntities.Count - 1); // since we added one extra to expected
        result.Updates.Should().Be(0);
        _dbSet.IncludingDeletedUnchecked().AsEnumerable().Should().BeEquivalentTo(_expectedEntities);
        await AssertEveryUserHasItsPerson();
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFullTwice_NoDuplicatePeople()
    {
        // arrange
        await Setup();
        var seeder = new TestUsersSeeder(context: DbContext, logger: _logger);
        await seeder.SeedAsync(by: _by, method: SeedApplicationDatabaseMethod.Fast, count: TotalReferencedEntities, cancellationToken: TestContext.Current.CancellationToken);

        // act
        var result = await seeder.SeedAsync(by: _by, method: SeedApplicationDatabaseMethod.Full, count: TotalReferencedEntities, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.Inserts.Should().Be(0);
        (await DbContext.People.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken)).Should().Be(TotalReferencedEntities + TestPeople.ContactCount);
        await AssertEveryUserHasItsPerson();
    }

    [Theory]
    [InlineData(SeedApplicationDatabaseMethod.Fast)]
    [InlineData(SeedApplicationDatabaseMethod.Full)]
    public async Task SeedAsync_NoExistingEntities_ContactsAndContactDetailsSeeded(SeedApplicationDatabaseMethod method)
    {
        // arrange
        await Setup();
        var seeder = new TestUsersSeeder(context: DbContext, logger: _logger);

        // act
        await seeder.SeedAsync(by: _by, method: method, count: TotalReferencedEntities, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        var contactIds = Enumerable.Range(TestPeople.FirstContactSequentialId, TestPeople.ContactCount).Select(TestPeople.GetId).ToList();
        (await DbContext.People.IncludingDeletedUnchecked().Where(x => contactIds.Contains(x.Id)).CountAsync(TestContext.Current.CancellationToken)).Should().Be(TestPeople.ContactCount);
        (await DbContext.Users.IncludingDeletedUnchecked().CountAsync(x => contactIds.Contains(x.PersonId), TestContext.Current.CancellationToken)).Should().Be(0);
        (await DbContext.EmailAddresses.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken)).Should().Be(5 + TestPeople.ContactCount); // predefined users and contacts
        (await DbContext.PhoneNumbers.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken)).Should().Be(2);
        (await DbContext.EmailAddresses.IncludingDeletedUnchecked().CountAsync(x => x.DeletedOn != null, TestContext.Current.CancellationToken)).Should().Be(0); // also not of the deleted user's person
    }

    [Fact]
    public async Task SeedAsync_MoreThanAThousandUsers_PeopleEmailAddressesAndPhoneNumbersHaveUniqueIds()
    {
        // arrange
        const int count = 1500; // more users than the contacts' first sequential id used to be
        await Setup();
        var seeder = new TestUsersSeeder(context: DbContext, logger: _logger);

        // act
        var result = await seeder.SeedAsync(by: _by, method: SeedApplicationDatabaseMethod.Fast, count: count, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.Inserts.Should().Be(count);
        (await DbContext.People.IncludingDeletedUnchecked().Select(x => x.Id).ToListAsync(TestContext.Current.CancellationToken)).Should().HaveCount(count + TestPeople.ContactCount).And.OnlyHaveUniqueItems();
        (await DbContext.EmailAddresses.IncludingDeletedUnchecked().Select(x => x.Id).ToListAsync(TestContext.Current.CancellationToken)).Should().OnlyHaveUniqueItems().And.HaveCountGreaterThanOrEqualTo(TestPeople.ContactCount);
        (await DbContext.PhoneNumbers.IncludingDeletedUnchecked().Select(x => x.Id).ToListAsync(TestContext.Current.CancellationToken)).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFullTwice_NoDuplicateEmailAddressesOrPhoneNumbers()
    {
        // arrange
        await Setup();
        var seeder = new TestUsersSeeder(context: DbContext, logger: _logger);
        await seeder.SeedAsync(by: _by, method: SeedApplicationDatabaseMethod.Full, count: TotalReferencedEntities, cancellationToken: TestContext.Current.CancellationToken);
        var (people, emailAddresses, phoneNumbers) = await Counts();

        // act
        var result = await seeder.SeedAsync(by: _by, method: SeedApplicationDatabaseMethod.Full, count: TotalReferencedEntities, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.Inserts.Should().Be(0);
        (await Counts()).Should().Be((people, emailAddresses, phoneNumbers));
        emailAddresses.Should().BeGreaterThan(0);
        phoneNumbers.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task SeedAsync_SeedingMethodFullWithExistingUserAndPerson_NoContactDetailsAddedForThatPerson()
    {
        // arrange
        await Setup(seededEntity: _seededEntity); // the person exists without contact details
        var seeder = new TestUsersSeeder(context: DbContext, logger: _logger);

        // act
        await seeder.SeedAsync(by: _by, method: SeedApplicationDatabaseMethod.Full, count: TotalReferencedEntities, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        (await DbContext.EmailAddresses.IncludingDeletedUnchecked().CountAsync(x => x.PersonId == _seededEntity.PersonId, TestContext.Current.CancellationToken)).Should().Be(0);
        (await DbContext.EmailAddresses.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken)).Should().Be(4 + TestPeople.ContactCount);
    }

    private async Task<(int People, int EmailAddresses, int PhoneNumbers)> Counts() => (
        await DbContext.People.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken),
        await DbContext.EmailAddresses.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken),
        await DbContext.PhoneNumbers.IncludingDeletedUnchecked().CountAsync(TestContext.Current.CancellationToken));

    private async static Task<List<User>> ExpectedEntities(int count = TotalReferencedEntities)
    {
        return await TestUsers.Generate(count: count).ToListAsync();
    }

    private User EntityFromIndex(int index) => _expectedEntities[index];

    private async Task Setup(User? seededEntity = null, Person? seededPerson = null)
    {
        if (seededEntity != null)
        {
            DbContext.People.Add(seededPerson ?? TestUsers.GetPerson(seededEntity, sequentialId: _expectedEntities.IndexOf(seededEntity) + 1)); // the users to seed are the first ones of the generated sequence
            _dbSet.Add(seededEntity);
            await DbContext.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);
        }
    }

    // every user has a person (the foreign key makes that certain), and the people are the generated ones: with names, and deleted when their user is
    private async Task AssertEveryUserHasItsPerson()
    {
        var users = await _dbSet.IncludingDeletedUnchecked().ToListAsync(TestContext.Current.CancellationToken);
        var people = await DbContext.People.IncludingDeletedUnchecked().ToDictionaryAsync(x => x.Id, TestContext.Current.CancellationToken);
        users.Should().OnlyContain(x => people.ContainsKey(x.PersonId));
        users.Select(x => x.PersonId).Should().OnlyHaveUniqueItems();
        foreach (var user in users.Where(x => x.Username != "username-extra"))
        {
            var person = people[user.PersonId];
            person.GivenName.Should().NotBeNullOrEmpty();
            person.FamilyName.Should().NotBeNullOrEmpty();
            person.DisplayName.Should().Be($"{person.GivenName} {person.FamilyName}");
            person.DeletedOn.Should().Be(user.DeletedOn);
        }
    }
}
