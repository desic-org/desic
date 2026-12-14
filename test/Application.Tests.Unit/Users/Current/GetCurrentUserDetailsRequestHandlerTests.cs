using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users.Current;
using Desic.Domain.People;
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
    public async Task Handle_UserDoesNotExist_NotFoundError()
    {
        (await Handle(9.ToGuid(), new Person { Id = 2.ToGuid() })).Error.Should().BeOfType<NotFoundError>();
    }

    private async Task<Result<CurrentUserModel>> Handle(Guid id, Person person)
    {
        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.Setup(x => x.Users).ReturnsDbSet([_user]);
        dbContext.Setup(x => x.People).ReturnsDbSet([new Person { Id = 3.ToGuid(), DisplayName = "Someone else" }, person]);
        var request = new GetCurrentUserDetailsRequest { CurrentUser = new CurrentUser(Id: id, Username: "username", Permissions: new HashSet<string> { "b", "a" }) };
        return await new GetCurrentUserDetailsRequestHandler(logger: NullLogger<GetCurrentUserDetailsRequestHandler>.Instance, dbContext: dbContext.Object).Handle(request, TestContext.Current.CancellationToken);
    }
}
