using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Entities;
using Desic.Domain.EntityTypes;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.TestData.People;
using Desic.Infrastructure.Data.TestData.Users;
using Microsoft.EntityFrameworkCore;

namespace Desic.Infrastructure.Tests.Unit.Data.Configurations;

public class SoftDeleteQueryFilterTests : ApplicationDbContextImSqliteDependencyTests
{
    [Fact]
    public void Model_AllSoftDeletableEntities_HaveTheirOwnSoftDeleteQueryFilter()
    {
        // arrange
        var softDeletableEntityTypes = DbContext.Model.GetEntityTypes().Where(x => x.ClrType.IsAssignableTo(typeof(SoftDeletableEntity))).ToList();

        // act & assert
        softDeletableEntityTypes.Should().NotBeEmpty();
        softDeletableEntityTypes.Should().AllSatisfy(x => x.GetDeclaredQueryFilters().Select(f => f.Key).Should().Contain(QueryFilters.SoftDelete(x.ClrType), because: $"{x.ClrType.Name} is soft deletable"));
        softDeletableEntityTypes.Select(x => QueryFilters.SoftDelete(x.ClrType)).Should().OnlyHaveUniqueItems(because: "otherwise ignoring the filter of one entity also ignores that of another");
    }

    [Fact]
    public async Task Query_SoftDeletedAndNotDeletedEntitiesExist_OnlyNotDeletedReturnedUnlessFilterIgnored()
    {
        // arrange
        var (notDeleted, deleted) = await AddUsersWithPeople();

        // act
        var filtered = await DbContext.Users.Select(x => x.Id).ToListAsync(TestContext.Current.CancellationToken);
        var unfiltered = await DbContext.Users.IncludingDeletedUnchecked().Select(x => x.Id).ToListAsync(TestContext.Current.CancellationToken);

        // assert
        filtered.Should().BeEquivalentTo([notDeleted.Id]);
        unfiltered.Should().BeEquivalentTo([notDeleted.Id, deleted.Id]);
    }

    [Fact]
    public async Task Query_FilterOfOneEntityIgnored_StillAppliedToOtherEntityInSameQuery()
    {
        // arrange: a user and their person are both deleted
        var (notDeleted, deleted) = await AddUsersWithPeople();

        // act
        var onlyUsers = await DbContext.Users.IncludingDeletedUnchecked().Select(x => new { x.Id, HasPerson = DbContext.People.Any(p => p.Id == x.PersonId) }).ToListAsync(TestContext.Current.CancellationToken);
        var onlyPeopleInSubquery = await DbContext.Users.Select(x => new { x.Id, HasPerson = DbContext.People.IncludingDeletedUnchecked().Any(p => p.Id == x.PersonId) }).ToListAsync(TestContext.Current.CancellationToken);
        var both = await DbContext.Users.IncludingDeletedUnchecked().Select(x => new { x.Id, HasPerson = DbContext.People.IncludingDeletedUnchecked().Any(p => p.Id == x.PersonId) }).ToListAsync(TestContext.Current.CancellationToken);

        // assert
        onlyUsers.Should().BeEquivalentTo([new { notDeleted.Id, HasPerson = true }, new { deleted.Id, HasPerson = false }]);
        onlyPeopleInSubquery.Should().BeEquivalentTo([new { notDeleted.Id, HasPerson = true }]);
        both.Should().BeEquivalentTo([new { notDeleted.Id, HasPerson = true }, new { deleted.Id, HasPerson = true }]);
    }

    // how EF Core works: when this changes, the comments and documentation that warn about it can go
    [Fact]
    public async Task Query_SameEntityTwiceAndFilterIgnoredInSubquery_IgnoredForBothUnlessDeletedOnIsCompared()
    {
        // arrange
        var (notDeleted, deleted) = await AddUsersWithPeople();
        var query = DbContext.Users.Where(x => DbContext.Users.IncludingDeletedUnchecked().Any(u => u.Id == x.Id));

        // act
        var both = await query.Select(x => x.Id).ToListAsync(TestContext.Current.CancellationToken);
        var onlyNotDeleted = await query.Where(x => x.DeletedOn == null).Select(x => x.Id).ToListAsync(TestContext.Current.CancellationToken);

        // assert
        both.Should().BeEquivalentTo([notDeleted.Id, deleted.Id]);
        onlyNotDeleted.Should().BeEquivalentTo([notDeleted.Id]);
    }

    private async Task<(User NotDeleted, User Deleted)> AddUsersWithPeople()
    {
        var notDeleted = TestUsers.User01Active;
        var deleted = TestUsers.User03DeletedInactive;
        DbContext.EntityTypes.Add(SystemEntityTypes.Label.ToEntity()); // needed due to foreign key constraints
        DbContext.People.AddRange(TestPeople.ForUser(notDeleted, sequentialId: 1, namePrefix: "Predefined"), TestPeople.ForUser(deleted, sequentialId: 3, namePrefix: "Predefined"));
        DbContext.Users.AddRange(notDeleted, deleted);
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DbContext.ChangeTracker.Clear();
        return (notDeleted, deleted);
    }
}
