using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Testing.Integration.Db;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Common;

// the kinds of queries that are refused are in SoftDeleteChoiceInterceptorTests, this shows that it is on for each provider
public class SoftDeleteChoiceTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    [Fact]
    public async Task Query_WithoutChoiceAboutDeletedRecords_Refused()
    {
        var dbContext = ServiceProvider.GetRequiredService<IApplicationDbContext>();

        var act = () => dbContext.Users.CountAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*User without a choice about deleted records*");
        (await dbContext.Users.WhereNotDeleted().CountAsync(TestContext.Current.CancellationToken)).Should().BePositive();
    }
}
