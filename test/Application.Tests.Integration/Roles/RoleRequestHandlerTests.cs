using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Roles;
using Desic.Application.Roles.AddPermission;
using Desic.Application.Roles.Create;
using Desic.Application.Roles.Delete;
using Desic.Application.Roles.Get;
using Desic.Application.Roles.List;
using Desic.Application.Roles.RemovePermission;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Domain.UserRoles;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Roles;

public class RoleRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly CurrentUser _administrator = new(Id: TestUsers.User01Active.Id, Username: TestUsers.User01Active.Username, Permissions: Permissions.All);

    [Theory]
    [InlineData("Admin")]
    [InlineData("aDMIN")]
    public async Task ListRolesRequestSend_SeededDatabase_AdministratorIncluded(string text)
    {
        var result = await Run(x => x.Send(new ListRolesRequest { Filter = new RolesFilter { NameContains = text } }, TestContext.Current.CancellationToken));
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(SystemRoles.Administrator.Id);
    }

    [Fact]
    public async Task ListRolesRequestSend_NameWithOtherCapitals_RoleFound()
    {
        var result = await Run(x => x.Send(new ListRolesRequest { Filter = new RolesFilter { Name = SystemRoles.Administrator.Name.ToUpperInvariant() } }, TestContext.Current.CancellationToken));
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(SystemRoles.Administrator.Id);
    }

    [Fact]
    public async Task AddAndRemoveRolePermissionRequestSend_Repeated_CurrentPermissionsReturnedAndHistoryKept()
    {
        // arrange
        var id = await Create("permission-history");

        // act and assert
        (await Add(id)).IsSuccess.Should().BeTrue();
        (await Add(id)).IsSuccess.Should().BeTrue(); // no change
        (await GetPermissions(id)).Should().Equal(Permissions.Users.Read);
        (await Remove(id)).IsSuccess.Should().BeTrue();
        (await Remove(id)).IsSuccess.Should().BeTrue(); // no change
        (await GetPermissions(id)).Should().BeEmpty();
        (await Add(id)).IsSuccess.Should().BeTrue();
        (await GetPermissions(id)).Should().Equal(Permissions.Users.Read);

        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var records = await dbContext.RolePermissions.IgnoreSoftDeleteFilter().Where(x => x.RoleId == id).ToListAsync(TestContext.Current.CancellationToken);
        records.Select(x => x.IsDeleted).Should().BeEquivalentTo([true, false]);
    }

    [Fact]
    public async Task AddRolePermissionRequestSend_Concurrent_AllSucceedAndAddedOnce()
    {
        // arrange
        var id = await Create("permission-concurrent");

        // act
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Add(id)));

        // assert
        results.Should().AllSatisfy(x => x.IsSuccess.Should().BeTrue());
        (await GetPermissions(id)).Should().Equal(Permissions.Users.Read);
    }

    [Fact]
    public async Task DeleteRoleRequestSend_RoleWithPermission_NotFoundAfterwardsAndNameAvailable()
    {
        // arrange
        const string name = "deleted-name";
        var id = await Create(name);
        await Add(id);

        // act
        var result = await Delete(id);

        // assert
        result.IsSuccess.Should().BeTrue();
        (await Run(x => x.Send(new GetRoleByIdRequest { Id = id }, TestContext.Current.CancellationToken))).Error.Should().BeOfType<NotFoundError>();
        (await Delete(id)).Error.Should().BeOfType<NotFoundError>();
        (await GetPermissions(await Create(name))).Should().BeEmpty(); // a new role, without the permissions of the deleted one
    }

    [Fact]
    public async Task DeleteRoleRequestSend_OnlyDeletedUsersOrRemovedFromUsers_Success()
    {
        // arrange
        var id = await Create("deleted-unused");
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var removed = new UserRole { Id = dbContext.CreateSequentialGuid(), RoleId = id, UserId = TestUsers.User01Active.Id };
        dbContext.UserRoles.AddRange(removed, new UserRole { Id = dbContext.CreateSequentialGuid(), RoleId = id, UserId = TestUsers.User03DeletedInactive.Id });
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        (await Delete(id)).Error.Should().BeOfType<ConflictError>();

        // act
        dbContext.UserRoles.Remove(removed);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        (await Delete(id)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task CreateRoleRequestSend_Concurrent_OneCreatedAndOthersConflict()
    {
        // act
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SendCreate("created-concurrent")));

        // assert
        results.Count(x => x.IsSuccess).Should().Be(1);
        results.Where(x => x.IsFailure).Should().AllSatisfy(x => x.Error.Should().BeOfType<ConflictError>());
    }

    [Fact]
    public async Task CreateRoleRequestSend_ExistingNameWithOtherCapitals_ConflictError()
    {
        await Create("created-capitals");
        (await SendCreate("Created-Capitals")).Error.Should().BeOfType<ConflictError>();
    }

    private Task<Result<Success>> Add(Guid id) => Run(x => x.Send(new AddRolePermissionRequest { CurrentUser = _administrator, Permission = Permissions.Users.Read, RoleId = id }, TestContext.Current.CancellationToken));
    private async Task<Guid> Create(string name) => (await SendCreate(name)).Value.Id;
    private Task<Result<Success>> Delete(Guid id) => Run(x => x.Send(new DeleteRoleRequest { Id = id }, TestContext.Current.CancellationToken));
    private async Task<IReadOnlyList<string>> GetPermissions(Guid id) => (await Run(x => x.Send(new GetRoleByIdRequest { Id = id }, TestContext.Current.CancellationToken))).Value.Permissions;
    private Task<Result<Success>> Remove(Guid id) => Run(x => x.Send(new RemoveRolePermissionRequest { Permission = Permissions.Users.Read, RoleId = id }, TestContext.Current.CancellationToken));
    private Task<Result<CreateRoleResult>> SendCreate(string name) => Run(x => x.Send(new CreateRoleRequest { Model = new CreateRole { Name = name } }, TestContext.Current.CancellationToken));

    // each request gets its own scope, as in the Api
    private async Task<T> Run<T>(Func<IMediator, Task<T>> send)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await send(scope.ServiceProvider.GetRequiredService<IMediator>());
    }
}
