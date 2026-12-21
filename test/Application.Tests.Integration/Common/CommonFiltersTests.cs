using AwesomeAssertions;
using Desic.Application.Common.Interfaces;
using Desic.Application.Roles;
using Desic.Application.Roles.List;
using Desic.Domain.Labels;
using Desic.Domain.Processes;
using Desic.Domain.Roles;
using Desic.Domain.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Common;

// what the common filters find; the functional tests check that every list has them
public class CommonFiltersTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    [Fact]
    public async Task ListRolesRequestSend_SeveralIds_ExistingItemsOnce()
    {
        // arrange
        var (first, second, other, deleted) = (NewRole("ids-first"), NewRole("ids-second"), NewRole("ids-other"), NewRole("ids-deleted"));
        await Add([first, second, other, deleted]);
        await Delete(deleted);

        // act
        var names = await ListNames(new RolesFilter { Id = [first.Id, second.Id, first.Id, deleted.Id, Guid.CreateVersion7()] });

        // assert
        names.Should().BeEquivalentTo("ids-first", "ids-second");
    }

    [Fact]
    public async Task ListRolesRequestSend_DatesOnTheBoundary_Included()
    {
        // arrange: dates that differ as little as possible, with another number of decimals
        var start = new DateTime(2026, 12, 9, 15, 5, 0, DateTimeKind.Utc);
        DateTime[] dates = [start.AddTicks(-1), start, start.AddTicks(1), start.AddMilliseconds(490), start.AddMilliseconds(500), start.AddMilliseconds(500).AddTicks(1), start.AddSeconds(1).AddTicks(-1), start.AddSeconds(1)];
        await Add(dates.Select((x, i) => NewRole($"boundary-{i}", createdOn: x, modifiedOn: x.AddDays(1))));

        // act and assert
        foreach (var date in dates)
        {
            (await ListNames(new RolesFilter { NameContains = "boundary-", CreatedOnMin = date })).Should().BeEquivalentTo(NamesOf(x => x >= date), because: $"{date:O}");
            (await ListNames(new RolesFilter { NameContains = "boundary-", CreatedOnMax = date })).Should().BeEquivalentTo(NamesOf(x => x <= date), because: $"{date:O}");
            (await ListNames(new RolesFilter { NameContains = "boundary-", ModifiedOnMin = date.AddDays(1) })).Should().BeEquivalentTo(NamesOf(x => x >= date), because: $"{date:O}");
            (await ListNames(new RolesFilter { NameContains = "boundary-", ModifiedOnMax = date.AddDays(1) })).Should().BeEquivalentTo(NamesOf(x => x <= date), because: $"{date:O}");
        }

        IEnumerable<string> NamesOf(Func<DateTime, bool> isExpected) => dates.Select((x, i) => (On: x, Name: $"boundary-{i}")).Where(x => isExpected(x.On)).Select(x => x.Name);
    }

    [Fact]
    public async Task ListRolesRequestSend_MinAfterMax_NothingFound()
    {
        var on = new DateTime(2026, 12, 9, 15, 5, 0, DateTimeKind.Utc);
        await Add([NewRole("min-after-max", createdOn: on, modifiedOn: on)]);

        (await ListNames(new RolesFilter { NameContains = "min-after-max", CreatedOnMin = on, CreatedOnMax = on })).Should().ContainSingle();
        (await ListNames(new RolesFilter { NameContains = "min-after-max", CreatedOnMin = on, CreatedOnMax = on.AddTicks(-1) })).Should().BeEmpty();
    }

    [Fact]
    public async Task ListRolesRequestSend_ByWhom_AnyOfTheValuesAndAllOfTheFilters()
    {
        // arrange
        var on = new DateTime(2026, 12, 9, 15, 5, 0, DateTimeKind.Utc);
        var (user, process) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var byUser = NewRole("whom-user", on, on);
        (byUser.CreatedById, byUser.CreatedByTypeId, byUser.ModifiedById, byUser.ModifiedByTypeId) = (user, User.ClassEntityType.Id, process, Process.ClassEntityType.Id);
        var byProcess = NewRole("whom-process", on, on);
        (byProcess.CreatedById, byProcess.CreatedByTypeId, byProcess.ModifiedById, byProcess.ModifiedByTypeId) = (process, Process.ClassEntityType.Id, user, User.ClassEntityType.Id);
        var byLabel = NewRole("whom-label", on, on);
        await Add([byUser, byProcess, byLabel]);

        // act and assert
        (await ListNames(new RolesFilter { NameContains = "whom-", CreatedById = [user] })).Should().BeEquivalentTo("whom-user");
        (await ListNames(new RolesFilter { NameContains = "whom-", CreatedById = [user, process, user] })).Should().BeEquivalentTo("whom-user", "whom-process");
        (await ListNames(new RolesFilter { NameContains = "whom-", CreatedByTypeKey = ["proc"] })).Should().BeEquivalentTo("whom-process");
        (await ListNames(new RolesFilter { NameContains = "whom-", CreatedByTypeKey = ["user", "labl", "user"] })).Should().BeEquivalentTo("whom-user", "whom-label");
        (await ListNames(new RolesFilter { NameContains = "whom-", ModifiedById = [user] })).Should().BeEquivalentTo("whom-process");
        (await ListNames(new RolesFilter { NameContains = "whom-", ModifiedById = [user, process, user] })).Should().BeEquivalentTo("whom-user", "whom-process");
        (await ListNames(new RolesFilter { NameContains = "whom-", ModifiedByTypeKey = ["USER"] })).Should().BeEquivalentTo("whom-process"); // capitals don't count
        (await ListNames(new RolesFilter { NameContains = "whom-", ModifiedByTypeKey = ["proc", "labl"] })).Should().BeEquivalentTo("whom-user", "whom-label");
        (await ListNames(new RolesFilter { NameContains = "whom-", CreatedById = [user], ModifiedByTypeKey = ["proc"] })).Should().BeEquivalentTo("whom-user");
        (await ListNames(new RolesFilter { NameContains = "whom-", CreatedById = [user], CreatedByTypeKey = ["proc"] })).Should().BeEmpty();
    }

    private static Role NewRole(string name, DateTime createdOn = default, DateTime modifiedOn = default)
    {
        var by = SystemLabels.System;
        return new Role { Id = Guid.CreateVersion7(), Name = name, CreatedById = by.Id, CreatedByTypeId = by.SystemEntityType.Id, CreatedOn = createdOn, ModifiedById = by.Id, ModifiedByTypeId = by.SystemEntityType.Id, ModifiedOn = modifiedOn };
    }

    private async Task Add(IEnumerable<Role> roles)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.Roles.AddRange(roles);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task Delete(Role role)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.Roles.Remove(role); // becomes a soft delete
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<IEnumerable<string>> ListNames(RolesFilter filter)
        => (await ServiceProvider.GetRequiredService<IMediator>().Send(new ListRolesRequest { CurrentUser = TestCallers.Nobody, Filter = filter }, TestContext.Current.CancellationToken)).Value.Items.Select(x => x.Name);
}
