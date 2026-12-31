using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.SystemStatuses;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration;
using Desic.Testing.Integration.Db;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text.RegularExpressions;

namespace Desic.Api.Tests.Functional;

// the sql statements in docs/maintenance.md are the last way out, so they have to work with the current tables
public partial class MaintenanceStatementsTests(SeededAppDatabase testDatabase, ITestOutputHelper output) : TestWebAppDependencyTests(testDatabase, output), IClassFixture<SeededAppDatabase>
{
    private readonly DbProvider _dbProvider = testDatabase.DbProvider;

    [Fact]
    public async Task StatementsOfTheDocument_SystemDownAndUserWhoKeepsClosingIt_UserDisabledAndSystemNormal()
    {
        // arrange
        var document = await File.ReadAllTextAsync(Path.Combine(GetSolutionDirectory(), "docs/maintenance.md"), TestContext.Current.CancellationToken);
        var statements = SqlBlocks().Matches(document).Select(x => x.Groups[1].Value).ToList();
        statements.Should().HaveCount(2); // sql server and sqlite
        var statement = statements.Single(x => x.Contains("app.", StringComparison.Ordinal) == (_dbProvider == DbProvider.SqlServer));
        statement.Should().Contain("'first-username'").And.Contain("'second-username'");
        statement = statement.Replace("first-username", TestUsers.User01Active.Username, StringComparison.Ordinal);
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        context.SystemStatuses.Add(new SystemStatus { Id = SystemStatus.SingleId, Mode = SystemMode.Down, Message = "closed" });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        (await GetMe()).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        // act
        var activeBefore = await context.Users.WhereNotDeleted().Where(x => x.IsActive).Select(x => x.Username).ToListAsync(TestContext.Current.CancellationToken);
        await context.Database.ExecuteSqlRawAsync(statement, TestContext.Current.CancellationToken);

        // assert
        var me = await GetMe();
        me.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        me.Content!.Type.Should().Be("urn:problem-type:user-not-active");
        me.Message.Headers.GetValues("System-Mode").Should().Equal("Normal");
        (await context.Users.WhereNotDeleted().Where(x => x.IsActive).Select(x => x.Username).ToListAsync(TestContext.Current.CancellationToken)).Should().BeEquivalentTo(activeBefore.Except([TestUsers.User01Active.Username])); // only the one in the statement
        (await context.SystemStatuses.SingleAsync(TestContext.Current.CancellationToken)).Message.Should().BeNull();
    }

    private Task<ObjectHttpResponse<ProblemDetails>> GetMe() => HttpClient.SendAsyncAndReadResponseAsJson<ProblemDetails>(request: new FluentHttpRequest(HttpMethod.Get, "/v1/me"), output: Output);

    private static string GetSolutionDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "Desic.slnx"))) directory = directory.Parent ?? throw new InvalidOperationException("The solution directory could not be found");
        return directory.FullName;
    }

    [GeneratedRegex(@"```sql\r?\n(.*?)```", RegexOptions.Singleline)]
    private static partial Regex SqlBlocks();
}
