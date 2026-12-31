using AwesomeAssertions;

namespace Desic.Infrastructure.Tests.Unit.Data.Configurations;

public class GlobalQueryFilterTests : ApplicationDbContextImSqliteDependencyTests
{
    // a global query filter also changes every join to its table: that makes lists slow, and items disappear because of what they refer to
    // so each query says itself what it leaves out (SoftDeleteQueries), and SoftDeleteChoiceInterceptor refuses the ones that don't
    [Fact]
    public void Model_AllEntities_HaveNoGlobalQueryFilter()
        => DbContext.Model.GetEntityTypes().Should().NotBeEmpty().And.AllSatisfy(x => x.GetDeclaredQueryFilters().Should().BeEmpty(because: $"the queries of {x.ClrType.Name} say themselves what they leave out"));
}
