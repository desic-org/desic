using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Users;
using Desic.Application.Users.Get;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Users.Get;

public class GetUserByIdRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    [Fact]
    public async Task GetUserByIdRequestSend_UserExists_SuccessWithExpectedUser()
    {
        // arrange
        var expected = TestUsers.User01Active.ToModel(displayName: "Predefined User 1"); // exists in seeded data
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var request = new GetUserByIdRequest { CurrentUser = TestCallers.Nobody, Id = expected.Id };

        // act
        var result = await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(expected, x => x.Excluding(x => x.Version)); // generated when seeded
    }

    [Fact]
    public async Task GetUserByIdRequestSend_UserDoesNotExist_NotFoundError()
    {
        // arrange
        var idThatDoesNotExist = new Guid("A0000000-0000-0000-0000-000000000001"); // does not exist in seeded data
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var request = new GetUserByIdRequest { CurrentUser = TestCallers.Nobody, Id = idThatDoesNotExist };

        // act
        var result = await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeOfType<NotFoundError>();
    }

    [Fact]
    public async Task GetUserByIdRequestSend_UserSoftDeleted_NotFoundError()
    {
        // arrange
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var request = new GetUserByIdRequest { CurrentUser = TestCallers.Nobody, Id = TestUsers.User03DeletedInactive.Id }; // exists (soft deleted) in seeded data

        // act
        var result = await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeOfType<NotFoundError>();
    }
}
