using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Testing.Integration.Db;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Common;

public class ListWithoutOrderTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    // for a list that can't be ordered by the caller, and so has no orderer that adds the id
    [Fact]
    public async Task ToListAsync_PageWithoutOrder_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>().Roles.WhereNotDeleted();

        var act = () => roles.Select(x => x.Name).Take(1).ToListAsync(TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<InvalidOperationException>()).WithMessage("*RowLimitingOperationWithoutOrderByWarning*");
    }
}
