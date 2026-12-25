using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users;
using Desic.Application.Users.Create;
using Desic.Application.Users.Current;
using Desic.Application.Users.Get;
using Desic.Application.Users.Preferences;
using Desic.Application.Users.Preferences.Reset;
using Desic.Application.Users.Preferences.UpdateAppearance;
using Desic.Application.Users.Preferences.UpdateList;
using Desic.Domain.UserAppearances;
using Desic.Domain.UserListPreferences;
using Desic.Testing.Integration.Db;
using DispatchR;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Users.Preferences;

public class UserPreferencesRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    [Fact]
    public async Task Send_ChoicesOfTwoUsers_ReadAsSavedUntilTheirOwnerResetsThem()
    {
        // arrange
        var (first, second) = (await CreateUser(), await CreateUser());
        var user = await GetUser(first);
        // the longest and most names, with characters that json writes in another way
        List<string> longest = [.. Enumerable.Range(0, UserListPreference.MaxColumns).Select(x => $"{x:00}{new string('é', UserListPreference.MaxLengthColumn - 2)}")];
        List<string> special = ["Created by", "é\"<\\'\n", "日本"];

        // act
        (await UpdateAppearance(first, MainColor.Purple, Theme.Light)).IsSuccess.Should().BeTrue();
        (await UpdateAppearance(first, MainColor.Teal, Theme.Dark)).IsSuccess.Should().BeTrue();
        (await UpdateList(first, "users", new() { AddedColumns = longest, HiddenColumns = special })).IsSuccess.Should().BeTrue();
        (await UpdateList(first, "people", new() { AddedColumns = ["Id"], HiddenColumns = [], PageSize = 25 })).IsSuccess.Should().BeTrue();
        (await UpdateList(first, "people", new() { AddedColumns = [], HiddenColumns = ["User", "Created"], PageSize = 50 })).IsSuccess.Should().BeTrue();
        (await UpdateAppearance(second, MainColor.Green, Theme.System)).IsSuccess.Should().BeTrue();
        (await UpdateList(second, "people", new() { AddedColumns = [], HiddenColumns = [], PageSize = 100 })).IsSuccess.Should().BeTrue();

        // assert
        var saved = await GetPreferences(first);
        saved.Appearance.Should().Be(new UserAppearanceModel { MainColor = MainColor.Teal, Theme = Theme.Dark });
        saved.Lists.Should().BeEquivalentTo(new UserListPreferenceModel[]
        {
            new() { AddedColumns = [], HiddenColumns = ["User", "Created"], List = "people", PageSize = 50 },
            new() { AddedColumns = longest, HiddenColumns = special, List = "users" },
        }, options => options.WithStrictOrdering());
        (await GetUser(first)).Should().BeEquivalentTo(user); // also the same version and modified date

        (await Reset(first)).IsSuccess.Should().BeTrue();
        (await Reset(first)).IsSuccess.Should().BeTrue(); // nothing left

        (await GetPreferences(first)).Should().BeEquivalentTo(new { Appearance = (UserAppearanceModel?)null, Lists = Array.Empty<UserListPreferenceModel>() });
        var other = await GetPreferences(second);
        other.Appearance.Should().Be(new UserAppearanceModel { MainColor = MainColor.Green, Theme = Theme.System });
        other.Lists.Should().ContainSingle().Which.PageSize.Should().Be(100);
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        (await dbContext.UserAppearances.AnyAsync(x => x.UserId == first, TestContext.Current.CancellationToken)).Should().BeFalse(); // really deleted
        (await dbContext.UserListPreferences.AnyAsync(x => x.UserId == first, TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    // what the handlers rely on when another request saves the first choice between their own query and save
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChanges_SavedByAnotherRequestSinceLoaded_UniqueConstraintException(bool list)
    {
        // arrange
        var userId = await CreateUser();
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        if (list) dbContext.UserListPreferences.Add(new UserListPreference { Id = dbContext.CreateSequentialGuid(), List = "people", UserId = userId });
        else dbContext.UserAppearances.Add(new UserAppearance { Id = dbContext.CreateSequentialGuid(), UserId = userId });
        var other = list ? await UpdateList(userId, "people", new() { AddedColumns = [], HiddenColumns = [] }) : await UpdateAppearance(userId, MainColor.Teal, Theme.Dark);
        other.IsSuccess.Should().BeTrue();

        // act
        var act = () => dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        await act.Should().ThrowAsync<UniqueConstraintException>();
    }

    // the same when another request removes all choices, both for a change and for removing them too
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task SaveChanges_ResetByAnotherRequestSinceLoaded_DbUpdateConcurrencyException(bool list, bool remove)
    {
        // arrange
        var userId = await CreateUser();
        (await UpdateAppearance(userId, MainColor.Teal, Theme.Dark)).IsSuccess.Should().BeTrue();
        (await UpdateList(userId, "people", new() { AddedColumns = [], HiddenColumns = [], PageSize = 25 })).IsSuccess.Should().BeTrue();
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        if (list)
        {
            var preference = await dbContext.UserListPreferences.AsTracking().SingleAsync(x => x.UserId == userId, TestContext.Current.CancellationToken);
            if (remove) dbContext.UserListPreferences.Remove(preference);
            else preference.HiddenColumns = ["User"];
        }
        else
        {
            var appearance = await dbContext.UserAppearances.AsTracking().SingleAsync(x => x.UserId == userId, TestContext.Current.CancellationToken);
            if (remove) dbContext.UserAppearances.Remove(appearance);
            else appearance.Theme = Theme.Light;
        }
        (await Reset(userId)).IsSuccess.Should().BeTrue();

        // act
        var act = () => dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Fact]
    public async Task Send_InvalidRequests_ValidationErrors() // the validators are found and run
    {
        var userId = await CreateUser();

        (await UpdateAppearance(userId, (MainColor)99, Theme.Dark)).Error.Should().BeOfType<ValidationError>().Which.Failures.Should().ContainKey("MainColor");
        (await UpdateList(userId, "People", new() { AddedColumns = [], HiddenColumns = [""], PageSize = 0 })).Error.Should().BeOfType<ValidationError>().Which.Failures.Keys.Should().BeEquivalentTo("List", "HiddenColumns", "PageSize");
    }

    private static CurrentUser Caller(Guid userId) => new(Id: userId, Username: "caller", Permissions: new HashSet<string>());

    // a new one for each test, because the tests of a class share the database
    private async Task<Guid> CreateUser() => (await Run(x => x.Send(new CreateUserRequest { Model = new CreateUser { Username = $"preferences-{Guid.CreateVersion7()}" } }, TestContext.Current.CancellationToken))).Value.Id;
    private async Task<UserPreferencesModel> GetPreferences(Guid userId) => (await Run(x => x.Send(new GetCurrentUserDetailsRequest { CurrentUser = Caller(userId) }, TestContext.Current.CancellationToken))).Value.Preferences;
    private async Task<UserModel> GetUser(Guid userId) => (await Run(x => x.Send(new GetUserByIdRequest { CurrentUser = TestCallers.Nobody, Id = userId }, TestContext.Current.CancellationToken))).Value;
    private Task<Result<Success>> Reset(Guid userId) => Run(x => x.Send(new ResetUserPreferencesRequest { CurrentUser = Caller(userId) }, TestContext.Current.CancellationToken));
    private Task<Result<Success>> UpdateAppearance(Guid userId, MainColor mainColor, Theme theme)
        => Run(x => x.Send(new UpdateUserAppearanceRequest { CurrentUser = Caller(userId), Model = new() { MainColor = mainColor, Theme = theme } }, TestContext.Current.CancellationToken));
    private Task<Result<Success>> UpdateList(Guid userId, string list, UpdateUserListPreference preference)
        => Run(x => x.Send(new UpdateUserListPreferenceRequest { CurrentUser = Caller(userId), List = list, Model = preference }, TestContext.Current.CancellationToken));

    // each request gets its own scope, as in the Api
    private async Task<T> Run<T>(Func<IMediator, Task<T>> send)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await send(scope.ServiceProvider.GetRequiredService<IMediator>());
    }
}
