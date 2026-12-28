using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users.Current;
using Desic.Application.Users.Preferences.Reset;
using Desic.Application.Users.Preferences.UpdateAppearance;
using Desic.Application.Users.Preferences.UpdateList;
using Desic.Domain.UserAppearances;
using Desic.Domain.UserListPreferences;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.Users.Preferences;

public class UserPreferencesRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private static readonly CurrentUser _caller = new(Id: Guid.CreateVersion7(), Username: "caller", Permissions: new HashSet<string>());
    private static readonly Guid _otherId = Guid.CreateVersion7();

    public UserPreferencesRequestHandlerTests() : base(o => new(o))
    {
        DbContext.UserAppearances.Add(new UserAppearance { Id = Guid.CreateVersion7(), MainColor = MainColor.Green, Theme = Theme.Light, UserId = _otherId });
        DbContext.UserListPreferences.Add(new UserListPreference { AddedColumns = ["Id"], HiddenColumns = ["User"], Id = Guid.CreateVersion7(), List = "people", PageSize = 100, UserId = _otherId });
        DbContext.SaveChanges();
        DbContext.ClearChangeTracker();
    }

    [Fact]
    public async Task UpdateAppearance_FirstAndNextChoice_OneRecordOfTheCallerWithTheLastOne()
    {
        // act
        (await UpdateAppearance(new() { MainColor = MainColor.Purple, Theme = Theme.Dark })).IsSuccess.Should().BeTrue();
        (await UpdateAppearance(new() { MainColor = MainColor.Teal, Theme = Theme.System })).IsSuccess.Should().BeTrue();

        // assert
        (await DbContext.UserAppearances.Where(x => x.UserId == _caller.Id).ToListAsync(TestContext.Current.CancellationToken)).Should().ContainSingle().Which.Should().BeEquivalentTo(new { MainColor = MainColor.Teal, Theme = Theme.System });
        await VerifyOtherUserUnchanged();
    }

    [Fact]
    public async Task UpdateList_FirstAndNextChoice_OneRecordPerListWithAllValuesReplaced()
    {
        // act
        (await UpdateList("people", new() { AddedColumns = ["Id", "Created by"], HiddenColumns = ["Created"], PageSize = 25 })).IsSuccess.Should().BeTrue();
        (await UpdateList("users", new() { AddedColumns = [], HiddenColumns = ["Active"], PageSize = 50 })).IsSuccess.Should().BeTrue();
        (await UpdateList("people", new() { AddedColumns = ["Modified by"], HiddenColumns = [] })).IsSuccess.Should().BeTrue();

        // assert
        var saved = await DbContext.UserListPreferences.Where(x => x.UserId == _caller.Id).OrderBy(x => x.List).ToListAsync(TestContext.Current.CancellationToken);
        saved.Select(x => (x.List, x.PageSize)).Should().Equal(("people", null), ("users", 50));
        saved[0].AddedColumns.Should().Equal("Modified by");
        saved[0].HiddenColumns.Should().BeEmpty();
        saved[1].HiddenColumns.Should().Equal("Active");
        await VerifyOtherUserUnchanged();
    }

    [Fact]
    public async Task UpdateList_MaximumReached_ValidationErrorOnlyForAnotherList()
    {
        // arrange
        for (var i = 0; i < UserListPreference.MaxPerUser; i++) (await UpdateList($"list-{i}", new() { AddedColumns = [], HiddenColumns = [] })).IsSuccess.Should().BeTrue();

        // act
        var another = await UpdateList("another", new() { AddedColumns = [], HiddenColumns = [] });
        var known = await UpdateList("list-0", new() { AddedColumns = [], HiddenColumns = [], PageSize = 25 });

        // assert
        another.Error.Should().BeOfType<ValidationError>().Which.Failures.Should().ContainSingle().Which.Key.Should().Be("List");
        known.IsSuccess.Should().BeTrue();
        (await DbContext.UserListPreferences.CountAsync(x => x.UserId == _caller.Id, TestContext.Current.CancellationToken)).Should().Be(UserListPreference.MaxPerUser);
    }

    [Fact]
    public async Task Reset_WithAndWithoutChoices_OnlyThoseOfTheCallerRemoved()
    {
        // arrange
        await UpdateAppearance(new() { MainColor = MainColor.Purple, Theme = Theme.Dark });
        await UpdateList("people", new() { AddedColumns = [], HiddenColumns = [], PageSize = 25 });
        await UpdateList("users", new() { AddedColumns = [], HiddenColumns = [], PageSize = 25 });

        // act
        (await Reset()).IsSuccess.Should().BeTrue();
        (await Reset()).IsSuccess.Should().BeTrue(); // nothing left

        // assert
        (await DbContext.UserAppearances.AnyAsync(x => x.UserId == _caller.Id, TestContext.Current.CancellationToken)).Should().BeFalse();
        (await DbContext.UserListPreferences.AnyAsync(x => x.UserId == _caller.Id, TestContext.Current.CancellationToken)).Should().BeFalse();
        await VerifyOtherUserUnchanged();
    }

    // another request saved the first choice (unique constraint) or removed all of them (concurrency) after this one looked for it
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Update_ChangedByConcurrentRequestBeforeSaving_ConflictError(bool removed)
    {
        // arrange
        var dbContext = NewDbContextThatThrows(removed ? new DbUpdateConcurrencyException() : new UniqueConstraintException("unique constraint violated"));

        // act and assert
        (await UpdateAppearance(new() { MainColor = MainColor.Purple, Theme = Theme.Dark }, dbContext)).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.ChangedConcurrently);
        (await UpdateList("people", new() { AddedColumns = [], HiddenColumns = [] }, dbContext)).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.ChangedConcurrently);
    }

    [Fact]
    public async Task Reset_RemovedByConcurrentRequestBeforeSaving_ConflictError()
        => (await Reset(NewDbContextThatThrows(new DbUpdateConcurrencyException()))).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.ChangedConcurrently);

    #region helpers
    private static IApplicationDbContext NewDbContextThatThrows(Exception exception)
    {
        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.Setup(x => x.UserAppearances).ReturnsDbSet([]);
        dbContext.Setup(x => x.UserListPreferences).ReturnsDbSet([]);
        dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(exception);
        return dbContext.Object;
    }

    private Task<Result<Success>> Reset(IApplicationDbContext? dbContext = null)
        => Run(x => new ResetUserPreferencesRequestHandler(NullLogger<ResetUserPreferencesRequestHandler>.Instance, x).Handle(new() { CurrentUser = _caller }, TestContext.Current.CancellationToken), dbContext);

    private Task<Result<Success>> UpdateAppearance(UpdateUserAppearance appearance, IApplicationDbContext? dbContext = null)
        => Run(x => new UpdateUserAppearanceRequestHandler(NullLogger<UpdateUserAppearanceRequestHandler>.Instance, x).Handle(new() { CurrentUser = _caller, Model = appearance }, TestContext.Current.CancellationToken), dbContext);

    private Task<Result<Success>> UpdateList(string list, UpdateUserListPreference preference, IApplicationDbContext? dbContext = null)
        => Run(x => new UpdateUserListPreferenceRequestHandler(NullLogger<UpdateUserListPreferenceRequestHandler>.Instance, x).Handle(new() { CurrentUser = _caller, List = list, Model = preference }, TestContext.Current.CancellationToken), dbContext);

    private async Task<Result<Success>> Run(Func<IApplicationDbContext, Task<Result<Success>>> handle, IApplicationDbContext? dbContext)
    {
        var result = await handle(dbContext ?? DbContext);
        DbContext.ClearChangeTracker(); // every request has its own context
        return result;
    }

    private async Task VerifyOtherUserUnchanged()
    {
        (await DbContext.UserAppearances.SingleAsync(x => x.UserId == _otherId, TestContext.Current.CancellationToken)).Should().BeEquivalentTo(new { MainColor = MainColor.Green, Theme = Theme.Light });
        var list = await DbContext.UserListPreferences.SingleAsync(x => x.UserId == _otherId, TestContext.Current.CancellationToken);
        (list.List, list.PageSize).Should().Be(("people", 100));
        list.AddedColumns.Should().Equal("Id");
        list.HiddenColumns.Should().Equal("User");
    }
    #endregion
}
