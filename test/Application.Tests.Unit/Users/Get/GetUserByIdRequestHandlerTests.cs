using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users;
using Desic.Application.Users.Get;
using Desic.Domain.People;
using Desic.Domain.Users;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.Users.Get;

public class GetUserByIdRequestHandlerTests
{
    private readonly ILogger<GetUserByIdRequestHandler> _logger = NullLogger<GetUserByIdRequestHandler>.Instance;
    private readonly Mock<IApplicationDbContext> _dbContext = new();
    private readonly Guid IdThatExists = 1.ToGuid();
    private readonly Guid PersonId = Guid.CreateVersion7();
    private readonly Guid IdThatDoesNotExist = Guid.AllBitsSet;

    [Fact]
    public async Task Handle_RequestedUserExists_ReturnsExpectedUser()
    {
        // arrange
        Setup();
        var expected = DomainUser().ToModel(displayName: "Display Name");
        var handler = new GetUserByIdRequestHandler(logger: _logger, dbContext: _dbContext.Object);
        var request = new GetUserByIdRequest
        {
            CurrentUser = TestCallers.Nobody,
            Id = IdThatExists,
        };

        // act
        var result = await handler.Handle(request, TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Id.Should().NotBeEmpty();
        result.Value.DisplayName.Should().Be("Display Name");
        result.Value.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task Handle_RequestedUserDoesNotExist_ReturnsNotFoundError()
    {
        // arrange
        Setup();
        var handler = new GetUserByIdRequestHandler(logger: _logger, dbContext: _dbContext.Object);
        var request = new GetUserByIdRequest
        {
            CurrentUser = TestCallers.Nobody,
            Id = IdThatDoesNotExist,
        };

        // act
        var result = await handler.Handle(request, TestContext.Current.CancellationToken);

        // assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeOfType<NotFoundError>();
    }

    private User DomainUser()
    {
        return new() { PersonId = PersonId, Id = IdThatExists, Username = "username" };
    }

    private void Setup(bool seedUser = true)
    {
        var users = new List<User>();
        if (seedUser) users.Add(DomainUser());
        _dbContext.Setup(x => x.Users).ReturnsDbSet(users);
        _dbContext.Setup(x => x.People).ReturnsDbSet([new Person { Id = PersonId, DisplayName = "Display Name" }]);
    }
}
