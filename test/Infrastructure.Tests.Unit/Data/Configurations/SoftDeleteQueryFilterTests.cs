using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Entities;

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
}
