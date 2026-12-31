using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.People.IdentityProvider;
using Desic.Application.Users;
using Desic.Application.Users.Current;
using Desic.Application.Users.Delete;
using Desic.Application.Users.Register;
using Desic.Domain.Authorization;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Users.Current;

public class GetCurrentUserDetailsRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    [Theory]
    [InlineData("details-with", "Ann Smith", "en-GB", "Europe/London")]
    [InlineData("details-without", null, null, null)]
    public async Task Send_RegisteredUser_UserWithValuesOfItsPerson(string username, string? displayName, string? locale, string? timeZone)
    {
        // arrange
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var registered = (await mediator.Send(new RegisterUserRequest
        {
            Identity = new ExternalIdentity(Issuer: "https://issuer.test/", Subject: username),
            Model = new RegisterUser { Username = username },
            Profile = IdentityProviderProfile.Create(displayName, null, null, locale, timeZone, null, false, null, false, null),
        }, TestContext.Current.CancellationToken)).Value;

        // act
        var result = await mediator.Send(new GetCurrentUserDetailsRequest { CurrentUser = new CurrentUser(Id: registered.Id, Username: username, Permissions: new HashSet<string> { "a" }) }, TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(registered); // the same user
        (result.Value.DisplayName, result.Value.Locale, result.Value.TimeZone).Should().Be((displayName, locale, timeZone));
        result.Value.Permissions.Should().Equal("a");
        result.Value.Preferences.Appearance.Should().BeNull(); // someone who never chose anything has no records
        result.Value.Preferences.Lists.Should().BeEmpty();
    }

    [Fact]
    public async Task Send_DeletedSinceTheRequestWasAuthorized_NotFoundError()
    {
        // arrange
        var user = TestUsers.User05Active;
        var currentUser = new CurrentUser(Id: user.Id, Username: user.Username, Permissions: Permissions.All) { IsAdministrator = true };
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        (await mediator.Send(new GetCurrentUserDetailsRequest { CurrentUser = currentUser }, TestContext.Current.CancellationToken)).IsSuccess.Should().BeTrue();
        (await mediator.Send(new DeleteUserRequest { CurrentUser = currentUser, Id = user.Id }, TestContext.Current.CancellationToken)).IsSuccess.Should().BeTrue();

        // act
        var result = await mediator.Send(new GetCurrentUserDetailsRequest { CurrentUser = currentUser }, TestContext.Current.CancellationToken);

        // assert
        result.Error.Should().BeOfType<NotFoundError>();
    }

    [Fact]
    public async Task Send_UserDoesNotExist_NotFoundError()
    {
        var request = new GetCurrentUserDetailsRequest { CurrentUser = new CurrentUser(Id: Guid.AllBitsSet, Username: "nobody", Permissions: new HashSet<string>()) };

        (await ServiceProvider.GetRequiredService<IMediator>().Send(request, TestContext.Current.CancellationToken)).Error.Should().BeOfType<NotFoundError>();
    }
}
