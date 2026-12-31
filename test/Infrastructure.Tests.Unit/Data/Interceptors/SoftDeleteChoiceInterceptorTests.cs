using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Users;
using Desic.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Desic.Infrastructure.Tests.Unit.Data.Interceptors;

public class SoftDeleteChoiceInterceptorTests : ApplicationDbContextImSqliteDependencyTests
{
    private static readonly Dictionary<string, Func<ApplicationDbContext, IQueryable<object>>> _refused = new()
    {
        ["no choice"] = x => x.Users,
        ["another condition"] = x => x.Set<User>().Where(u => u.IsActive),
        ["only deleted ones"] = x => x.Users.Where(u => u.DeletedOn != null),
        ["not deleted, or something else"] = x => x.Users.Where(u => u.DeletedOn == null || u.IsActive),
        ["not deleted, and something else"] = x => x.Users.Where(u => u.DeletedOn == null && u.IsActive), // allowed as two conditions, which is easier to check
        ["filters ignored"] = x => x.Users.IgnoreQueryFilters(),
        ["another filter ignored"] = x => x.Users.IgnoreQueryFilters(["Tenant"]),
        ["choice after Take"] = x => x.Users.OrderBy(u => u.Id).Take(3).Where(u => u.DeletedOn == null),
        ["only a value selected"] = x => x.Users.Select(u => u.PersonId).Select(i => new { i }),
        ["sql"] = x => x.Users.FromSqlRaw("SELECT * FROM Users"),
        ["other table in a condition"] = x => x.Users.WhereNotDeleted().Where(u => x.People.Any(p => p.Id == u.PersonId)),
        ["table in a condition of one without soft delete"] = x => x.UserIdentities.Where(i => x.Users.Any(u => u.Id == i.UserId)),
        ["condition on the other table"] = x => x.Users.WhereNotDeleted().Where(u => x.People.Where(p => u.DeletedOn == null).Select(p => p.Id).Any()),
        ["choice for a table in the result"] = x => x.Users.Where(u => u.IsActive).Select(u => x.People.WhereNotDeleted().First(p => p.Id == u.PersonId)).Where(p => p.DeletedOn == null),
        ["joined table"] = x => x.Users.WhereNotDeleted().Join(x.People, u => u.PersonId, p => p.Id, (u, p) => p),
        ["left joined table"] = x => x.Users.WhereNotDeleted().LeftJoin(x.People, u => u.PersonId, p => p.Id, (u, p) => u),
        ["choice after a join"] = x => x.Users.Join(x.People.WhereNotDeleted(), u => u.PersonId, p => p.Id, (u, p) => u).Where(u => u.DeletedOn == null),
        ["union"] = x => x.Users.WhereNotDeleted().Union(x.Users),
        ["same table in a condition"] = x => x.Users.WhereNotDeleted().Where(u => x.Users.Any(o => o.Id == u.Id)),
        ["same table concatenated"] = x => SameTable(x.Users, (a, b) => a.WhereNotDeleted().Concat(b)),
        ["same table joined"] = x => SameTable(x.Users, (a, b) => a.WhereNotDeleted().Join(b, u => u.Id, u => u.Id, (u, o) => o)),
        ["same table joined, the first one"] = x => SameTable(x.Users, (a, b) => a.Join(b.WhereNotDeleted(), u => u.Id, u => u.Id, (u, o) => u)),
        ["same variable in a condition"] = x => SameTable(x.Users, (a, b) => a.WhereNotDeleted().Where(u => b.Any(o => o.Id == u.Id))),
        ["same variable, only a choice in the condition"] = x => SameTable(x.Users, (a, b) => a.Where(u => b.WhereNotDeleted().Any(o => o.Id == u.Id))),
        ["same variable, deleted ones included"] = x => SameTable(x.Users, (a, b) => a.IncludingDeletedUnchecked().Where(u => b.Any(o => o.Id == u.Id))),
    };

    private static readonly Dictionary<string, Func<ApplicationDbContext, IQueryable<object>>> _allowed = new()
    {
        ["not deleted"] = x => x.Users.WhereNotDeleted(),
        ["deleted ones included"] = x => x.Users.IncludingDeletedUnchecked(),
        ["choice after tracking, conditions and an order"] = x => x.Users.AsTracking().Where(u => u.IsActive).OrderBy(u => u.Username).ThenBy(u => u.Id).Where(u => u.DeletedOn == null).Take(3),
        ["only deleted ones"] = x => x.Users.AsNoTracking().IncludingDeletedUnchecked().Where(u => u.DeletedOn != null),
        ["other table in a condition"] = x => x.Users.WhereNotDeleted().Where(u => x.People.WhereNotDeleted().Any(p => p.Id == u.PersonId)),
        ["same table in a condition"] = x => x.Users.WhereNotDeleted().Where(u => x.Users.IncludingDeletedUnchecked().Any(o => o.Id == u.Id)),
        ["tag and identity resolution"] = x => x.Users.TagWith("tag").AsNoTrackingWithIdentityResolution().WhereNotDeleted(),
        ["no soft delete"] = x => x.UserIdentities,
        ["no soft delete, other base class"] = x => x.EntityTypes,
    };

    // these have no query to add a choice to, or one that is easy to forget
    private static readonly Dictionary<string, Func<ApplicationDbContext, Task>> _refusedMethods = new()
    {
        ["ExecuteUpdate"] = x => x.Users.ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, true), Ct),
        ["ExecuteDelete"] = x => x.Users.Where(u => u.IsActive).ExecuteDeleteAsync(Ct),
        ["Count"] = x => x.Users.CountAsync(Ct),
        ["compiled query"] = x => EF.CompileAsyncQuery((ApplicationDbContext c) => c.Users.Count())(x),
        ["Find"] = x => x.Users.FindAsync([Guid.Empty], Ct).AsTask(),
        ["Reload"] = x => x.Entry(NewUser()).ReloadAsync(Ct),
        ["GetDatabaseValues"] = x => x.Entry(NewUser()).GetDatabaseValuesAsync(Ct),
    };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<string> Refused => [.. _refused.Keys];
    public static TheoryData<string> Allowed => [.. _allowed.Keys];
    public static TheoryData<string> RefusedMethods => [.. _refusedMethods.Keys];

    // also the second time: EF Core keeps queries that it compiled before, but not one that was refused
    [Theory]
    [MemberData(nameof(Refused))]
    public async Task Query_WithoutChoice_RefusedEveryTime(string query)
    {
        for (var round = 0; round < 2; round++) await AssertRefused(() => _refused[query](DbContext).ToListAsync(Ct));
    }

    [Theory]
    [MemberData(nameof(RefusedMethods))]
    public async Task Method_WithoutChoice_RefusedEveryTime(string method)
    {
        for (var round = 0; round < 2; round++) await AssertRefused(() => _refusedMethods[method](DbContext));
    }

    [Theory]
    [MemberData(nameof(Allowed))]
    public async Task Query_WithChoice_Allowed(string query)
    {
        var act = () => _allowed[query](DbContext).ToListAsync(Ct);

        for (var round = 0; round < 2; round++) await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Query_SeveralTablesWithoutChoice_MessageNamesEachWithoutValues()
    {
        const string username = "a-secret-value";

        var act = () => DbContext.Users.Where(u => u.Username == username && DbContext.People.Any(p => p.Id == u.PersonId)).ToListAsync(Ct);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should()
            .Be("A query reads Person and User without a choice about deleted records. Add WhereNotDeleted() after the table, or IncludingDeletedUnchecked() if it has to find deleted ones too.");
    }

    private static async Task AssertRefused(Func<Task> act) => await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*without a choice about deleted records*");

    private static IQueryable<User> SameTable(IQueryable<User> users, Func<IQueryable<User>, IQueryable<User>, IQueryable<User>> query) => query(users, users);

    private static User NewUser() => new() { Id = Guid.CreateVersion7(), PersonId = Guid.CreateVersion7(), Username = "someone" };
}
