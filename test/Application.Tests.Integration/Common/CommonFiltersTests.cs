using AwesomeAssertions;
using Desic.Application.Common.Interfaces;
using Desic.Application.Roles;
using Desic.Application.Roles.List;
using Desic.Domain.Roles;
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

    private static Role NewRole(string name) => new() { Id = Guid.CreateVersion7(), Name = name };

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
        => (await ServiceProvider.GetRequiredService<IMediator>().Send(new ListRolesRequest { Filter = filter }, TestContext.Current.CancellationToken)).Value.Items.Select(x => x.Name);
}
