using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users.Current;
using Desic.Application.Users.Preferences;
using Desic.Domain.People;
using Desic.Domain.UserAppearances;
using Desic.Domain.UserListPreferences;
using Desic.Domain.Users;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.Users.Current;

public class GetCurrentUserDetailsRequestHandlerTests
{
    private readonly User _user = new() { Id = 1.ToGuid(), IsActive = true, PersonId = 2.ToGuid(), Username = "username" };

    [Theory]
    [InlineData("nl-NL", "Europe/Amsterdam")]
    [InlineData(null, null)]
    public async Task Handle_UserExists_UserWithValuesOfItsPersonAndOrderedPermissions(string? locale, string? timeZone)
    {
        // act
        var result = await Handle(1.ToGuid(), new Person { Id = 2.ToGuid(), DisplayName = "Display Name", Locale = locale, TimeZone = timeZone });

        // assert
        result.Value.Should().BeEquivalentTo(new { _user.Id, _user.IsActive, _user.PersonId, _user.Username, DisplayName = "Display Name", Locale = locale, TimeZone = timeZone });
        result.Value.Permissions.Should().Equal("a", "b");
    }

    [Fact]
    public async Task Handle_NothingChosen_NoAppearanceAndNoLists() // only of someone else
    {
        // act
        var result = await Handle(1.ToGuid(), new Person { Id = 2.ToGuid() }, [NewAppearance(9.ToGuid())], [NewListPreference(9.ToGuid(), "people")]);

        // assert
        result.Value.Preferences.Appearance.Should().BeNull();
        result.Value.Preferences.Lists.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_Preferences_OnlyThoseOfTheUserOrderedByList()
    {
        // act
        var result = await Handle(1.ToGuid(), new Person { Id = 2.ToGuid() },
            [NewAppearance(9.ToGuid()), new UserAppearance { MainColor = MainColor.Teal, Theme = Theme.Dark, UserId = 1.ToGuid() }],
            [NewListPreference(9.ToGuid(), "roles"), NewListPreference(1.ToGuid(), "users"), new UserListPreference { AddedColumns = ["Id"], HiddenColumns = ["User", "Created"], List = "people", PageSize = 25, UserId = 1.ToGuid() }]);

        // assert
        result.Value.Preferences.Should().BeEquivalentTo(new UserPreferencesModel
        {
            Appearance = new() { MainColor = MainColor.Teal, Theme = Theme.Dark },
            Lists =
            [
                new() { AddedColumns = ["Id"], HiddenColumns = ["User", "Created"], List = "people", PageSize = 25 },
                new() { AddedColumns = [], HiddenColumns = [], List = "users" },
            ],
        }, options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task Handle_UserDoesNotExist_NotFoundError()
    {
        (await Handle(9.ToGuid(), new Person { Id = 2.ToGuid() })).Error.Should().BeOfType<NotFoundError>();
    }

    private static UserAppearance NewAppearance(Guid userId) => new() { MainColor = MainColor.Green, Theme = Theme.Light, UserId = userId };
    private static UserListPreference NewListPreference(Guid userId, string list) => new() { List = list, UserId = userId };

    private async Task<Result<CurrentUserModel>> Handle(Guid id, Person person, UserAppearance[]? appearances = null, UserListPreference[]? listPreferences = null)
    {
        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.Setup(x => x.Users).ReturnsDbSet([_user]);
        dbContext.Setup(x => x.People).ReturnsDbSet([new Person { Id = 3.ToGuid(), DisplayName = "Someone else" }, person]);
        dbContext.Setup(x => x.UserAppearances).ReturnsDbSet(appearances ?? []);
        dbContext.Setup(x => x.UserListPreferences).ReturnsDbSet(listPreferences ?? []);
        var request = new GetCurrentUserDetailsRequest { CurrentUser = new CurrentUser(Id: id, Username: "username", Permissions: new HashSet<string> { "b", "a" }) };
        return await new GetCurrentUserDetailsRequestHandler(logger: NullLogger<GetCurrentUserDetailsRequestHandler>.Instance, dbContext: dbContext.Object).Handle(request, TestContext.Current.CancellationToken);
    }
}
