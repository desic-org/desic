using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Extensions;
using Desic.Domain.EntityTypes;
using Desic.Domain.Labels;
using Desic.Domain.Processes;
using Desic.Shared.Extensions;
using Microsoft.EntityFrameworkCore;

namespace Desic.Infrastructure.Tests.Unit.Data.Configurations;

public class UtcDatesTests : ApplicationDbContextImSqliteDependencyTests
{
    private static readonly DateTime Now = new(2026, 12, 9, 15, 5, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public async Task SaveChanges_DateNotInUtc_Fails(DateTimeKind kind)
    {
        // arrange
        DbContext.EntityTypes.Add(SystemEntityTypes.Label.ToEntity()); // needed due to foreign key constraints
        var process = new Process { Id = 1.ToGuid(), Name = "name", StartedOn = DateTime.SpecifyKind(Now, kind) };
        process.SetCreatedAndModifiedBy(SystemLabels.System, on: Now);
        DbContext.Processes.Add(process);

        // act
        var act = () => DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        var exception = (await act.Should().ThrowAsync<Exception>()).Which;
        exception.GetBaseException().Message.Should().Contain("must be in UTC").And.Contain(kind.ToString());
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public async Task Query_DateNotInUtc_Fails(DateTimeKind kind)
    {
        // arrange
        var date = DateTime.SpecifyKind(Now, kind);

        // act
        var act = () => DbContext.Processes.WhereNotDeleted().Where(x => x.StartedOn >= date).ToListAsync(TestContext.Current.CancellationToken);

        // assert
        (await act.Should().ThrowAsync<Exception>()).Which.GetBaseException().Message.Should().Contain("must be in UTC");
    }
}
