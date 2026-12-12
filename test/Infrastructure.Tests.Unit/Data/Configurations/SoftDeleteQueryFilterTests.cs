using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Entities;
using Desic.Domain.EntityTypes;
using Desic.Infrastructure.Data.TestData.People;
using Desic.Infrastructure.Data.TestData.Users;
using Microsoft.EntityFrameworkCore;

namespace Desic.Infrastructure.Tests.Unit.Data.Configurations;

public class SoftDeleteQueryFilterTests : ApplicationDbContextImSqliteDependencyTests
{
    [Fact]
    public void Model_AllSoftDeletableEntities_HaveSoftDeleteQueryFilter()
    {
        // arrange
        var softDeletableEntityTypes = DbContext.Model.GetEntityTypes().Where(x => x.ClrType.IsAssignableTo(typeof(SoftDeletableEntity))).ToList();

        // act & assert
        softDeletableEntityTypes.Should().NotBeEmpty();
        softDeletableEntityTypes.Should().AllSatisfy(x => x.GetDeclaredQueryFilters().Select(f => f.Key).Should().Contain(QueryFilters.SoftDelete, because: $"{x.ClrType.Name} is soft deletable"));
    }

    [Fact]
    public async Task Query_SoftDeletedAndNotDeletedEntitiesExist_OnlyNotDeletedReturnedUnlessFilterIgnored()
    {
        // arrange
        var notDeleted = TestUsers.User01Active;
        var deleted = TestUsers.User03DeletedInactive;
        DbContext.EntityTypes.Add(SystemEntityTypes.Label.ToEntity()); // needed due to foreign key constraints
        DbContext.People.AddRange(TestPeople.ForUser(notDeleted, sequentialId: 1, namePrefix: "Predefined"), TestPeople.ForUser(deleted, sequentialId: 3, namePrefix: "Predefined"));
        DbContext.Users.AddRange(notDeleted, deleted);
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DbContext.ChangeTracker.Clear();

        // act
        var filtered = await DbContext.Users.Select(x => x.Id).ToListAsync(TestContext.Current.CancellationToken);
        var unfiltered = await DbContext.Users.IgnoreSoftDeleteFilter().Select(x => x.Id).ToListAsync(TestContext.Current.CancellationToken);

        // assert
        filtered.Should().BeEquivalentTo([notDeleted.Id]);
        unfiltered.Should().BeEquivalentTo([notDeleted.Id, deleted.Id]);
    }
}
