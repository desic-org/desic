using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users;
using Desic.Application.Users.Create;
using Desic.Application.Users.Current;
using Desic.Application.Users.Get;
using Desic.Application.Users.Update;
using Desic.Domain.Authorization;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Users.Update;

public class UpdateUserRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly CurrentUser _administrator = new(Id: TestUsers.User01Active.Id, Username: TestUsers.User01Active.Username, Permissions: Permissions.All) { IsAdministrator = true };

    [Fact]
    public async Task Send_ValidRequest_SavedWithNewVersion()
    {
        // arrange
        var created = await Create("update-valid");

        // act
        var result = await Update(created.Id, "update-valid-new", created.Version);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Username.Should().Be("update-valid-new");
        result.Value.Version.Should().NotBe(created.Version);
        var stored = await Get(created.Id);
        stored.Should().BeEquivalentTo(result.Value);
        stored.Modified.On.Should().BeAfter(stored.Created.On);
    }

    [Fact]
    public async Task Send_NothingChanged_VersionKept()
    {
        // arrange
        var created = await Create("update-unchanged");

        // act
        var result = await Update(created.Id, "update-unchanged", created.Version);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Version.Should().Be(created.Version);
        (await Get(created.Id)).Version.Should().Be(created.Version);
    }

    [Fact]
    public async Task Send_OutdatedVersion_VersionMismatchErrorAndFirstChangeKept()
    {
        // arrange
        var created = await Create("update-outdated");
        (await Update(created.Id, "update-outdated-first", created.Version)).IsSuccess.Should().BeTrue();

        // act
        var result = await Update(created.Id, "update-outdated-second", created.Version);

        // assert
        result.Error.Should().BeOfType<VersionMismatchError>();
        (await Get(created.Id)).Username.Should().Be("update-outdated-first");
    }

    [Fact]
    public async Task Send_ConcurrentRequestsWithSameVersion_OneSuccessAndOthersVersionMismatchError()
    {
        // arrange
        const int concurrentRequestCount = 5;
        var created = await Create("update-concurrent");

        // act
        var results = await Task.WhenAll(Enumerable.Range(0, concurrentRequestCount).Select(x => Update(created.Id, $"update-concurrent-{x}", created.Version)));

        // assert
        var succeeded = results.Should().ContainSingle(x => x.IsSuccess).Which.Value;
        results.Where(x => !x.IsSuccess).Should().AllSatisfy(x => x.Error.Should().BeOfType<VersionMismatchError>());
        (await Get(created.Id)).Username.Should().Be(succeeded.Username);
    }

    // what the handler relies on when a concurrent request saves between its own query and save (which the test above doesn't always reach)
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChanges_ChangedSinceLoaded_DbUpdateConcurrencyException(bool remove)
    {
        // arrange
        var created = await Create($"update-loaded-{remove}");
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var user = await dbContext.Users.WhereNotDeleted().AsTracking().SingleAsync(x => x.Id == created.Id, TestContext.Current.CancellationToken);
        (await Update(created.Id, $"update-loaded-{remove}-first", created.Version)).IsSuccess.Should().BeTrue();
        if (remove) dbContext.Users.Remove(user);
        else user.Username = $"update-loaded-{remove}-second";

        // act
        var act = () => dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Fact]
    public async Task Send_UsernameOfSoftDeletedUser_ConflictError()
    {
        var created = await Create("update-reserved");
        (await Update(created.Id, TestUsers.User03DeletedInactive.Username, created.Version)).Error.Should().BeOfType<ConflictError>();
    }

    [Fact]
    public async Task Send_UsernameOfOtherUserWithOtherCapitals_ConflictError()
    {
        var created = await Create("update-capitals");
        (await Update(created.Id, TestUsers.User01Active.Username.ToUpperInvariant(), created.Version)).Error.Should().BeOfType<ConflictError>();
    }

    [Fact]
    public async Task Send_OnlyCasingOfUsernameChanged_Success() // not a conflict with itself, although usernames are compared without regard to capitals
    {
        var created = await Create("update-casing");
        (await Update(created.Id, "Update-Casing", created.Version)).IsSuccess.Should().BeTrue();
        (await Get(created.Id)).Username.Should().Be("Update-Casing");
    }

    [Fact]
    public async Task Send_SoftDeletedUser_NotFoundError()
        => (await Update(TestUsers.User03DeletedInactive.Id, "update-deleted", Guid.Empty)).Error.Should().BeOfType<NotFoundError>();

    private async Task<CreateUserResult> Create(string username) => (await Run(x => x.Send(new CreateUserRequest { Model = new CreateUser { Username = username } }, TestContext.Current.CancellationToken))).Value;
    private async Task<UserModel> Get(Guid id) => (await Run(x => x.Send(new GetUserByIdRequest { CurrentUser = TestCallers.Nobody, Id = id }, TestContext.Current.CancellationToken))).Value;
    private Task<Result<UserModel>> Update(Guid id, string username, Guid version)
        => Run(x => x.Send(new UpdateUserRequest { CurrentUser = _administrator, Id = id, Model = new UpdateUser { Username = username }, Version = version }, TestContext.Current.CancellationToken));

    // each request gets its own scope, as in the Api
    private async Task<T> Run<T>(Func<IMediator, Task<T>> send)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await send(scope.ServiceProvider.GetRequiredService<IMediator>());
    }
}
