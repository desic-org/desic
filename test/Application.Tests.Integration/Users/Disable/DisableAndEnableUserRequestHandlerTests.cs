using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users;
using Desic.Application.Users.Access.AddRole;
using Desic.Application.Users.Current;
using Desic.Application.Users.Disable;
using Desic.Application.Users.Enable;
using Desic.Application.Users.Get;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Domain.UserIdentities;
using Desic.Domain.UserRoles;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Users.Disable;

public class DisableAndEnableUserRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly CurrentUser _administrator = new(Id: TestUsers.User01Active.Id, Username: TestUsers.User01Active.Username, Permissions: Permissions.All) { IsAdministrator = true };

    [Fact]
    public async Task Send_DisabledAndEnabled_SavedWithNewVersion()
    {
        // arrange
        var id = TestUsers.User04Active.Id;
        var before = await Get(id);

        // act
        (await Disable(id)).IsSuccess.Should().BeTrue();
        var disabled = await Get(id);
        (await Disable(id)).IsSuccess.Should().BeTrue(); // no change
        var disabledAgain = await Get(id);
        (await Enable(id)).IsSuccess.Should().BeTrue();
        var enabled = await Get(id);

        // assert
        new[] { before, disabled, enabled }.Select(x => x.IsActive).Should().Equal(true, false, true);
        new[] { before, disabled, enabled }.Select(x => x.Version).Should().OnlyHaveUniqueItems(); // so edits based on outdated values are detected
        disabledAgain.Should().BeEquivalentTo(disabled);
    }

    [Fact]
    public async Task Send_AdministratorAndFormerAdministrator_OnlyTheFormerOneChangedByOthers()
    {
        // arrange
        var user = TestUsers.User02Inactive;
        var caller = new CurrentUser(Id: Guid.CreateVersion7(), Username: "caller", Permissions: Permissions.All);
        await Change(x => x.UserRoles.Add(new UserRole { Id = x.CreateSequentialGuid(), RoleId = SystemRoles.Administrator.Id, UserId = user.Id }));

        // act
        var administrator = await Enable(user.Id, caller);
        var role = await Load(x => x.UserRoles.WhereNotDeleted().SingleAsync(r => r.UserId == user.Id, TestContext.Current.CancellationToken));
        await Change(x => x.UserRoles.Remove(role)); // soft deleted by the interceptor
        var former = await Enable(user.Id, caller);

        // assert
        administrator.Error.Should().BeOfType<PermissionRequiredError>();
        former.IsSuccess.Should().BeTrue();
        (await Get(user.Id)).IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Send_LastAdministratorDisabled_ConflictErrorUntilAnotherCanSignIn()
    {
        // arrange
        var (userId, otherId) = (TestUsers.User01Active.Id, TestUsers.User05Active.Id);
        await MakeAdministrator(userId);
        await MakeAdministrator(otherId);
        (await Disable(otherId)).IsSuccess.Should().BeTrue();

        // act and assert
        (await Disable(userId)).Error.Should().BeOfType<ConflictError>();
        (await Enable(otherId)).IsSuccess.Should().BeTrue();
        (await Disable(userId)).IsSuccess.Should().BeTrue();
        (await Disable(otherId)).Error.Should().BeOfType<ConflictError>();
    }

    [Fact]
    public async Task Send_SoftDeletedUser_NotFoundError()
    {
        (await Disable(TestUsers.User03DeletedInactive.Id)).Error.Should().BeOfType<NotFoundError>();
        (await Enable(TestUsers.User03DeletedInactive.Id)).Error.Should().BeOfType<NotFoundError>();
    }

    private Task<Result<Success>> Disable(Guid id) => Run(x => x.Send(new DisableUserRequest { CurrentUser = _administrator, Id = id }, TestContext.Current.CancellationToken));
    private Task<Result<Success>> Enable(Guid id, CurrentUser? caller = null) => Run(x => x.Send(new EnableUserRequest { CurrentUser = caller ?? _administrator, Id = id }, TestContext.Current.CancellationToken));
    private async Task<UserModel> Get(Guid id) => (await Run(x => x.Send(new GetUserByIdRequest { CurrentUser = TestCallers.Nobody, Id = id }, TestContext.Current.CancellationToken))).Value;

    // one who can sign in
    private async Task MakeAdministrator(Guid userId)
    {
        (await Run(x => x.Send(new AddUserRoleRequest { CurrentUser = _administrator, RoleId = SystemRoles.Administrator.Id, UserId = userId }, TestContext.Current.CancellationToken))).IsSuccess.Should().BeTrue();
        await Change(x => x.UserIdentities.Add(new UserIdentity { Id = x.CreateSequentialGuid(), Issuer = "https://issuer.test/", Subject = $"{userId}", UserId = userId }));
    }

    private async Task Change(Action<IApplicationDbContext> change)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        change(dbContext);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<T> Load<T>(Func<IApplicationDbContext, Task<T>> query)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<IApplicationDbContext>());
    }

    // each request gets its own scope, as in the Api
    private async Task<T> Run<T>(Func<IMediator, Task<T>> send)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await send(scope.ServiceProvider.GetRequiredService<IMediator>());
    }
}
