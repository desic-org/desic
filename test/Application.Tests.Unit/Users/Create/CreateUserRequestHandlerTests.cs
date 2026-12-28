using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users.Create;
using Desic.Domain.People;
using Desic.Domain.Users;
using Desic.Shared.Extensions;
using EntityFramework.Exceptions.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.Users.Create;

public class CreateUserRequestHandlerTests
{
    private readonly ILogger<CreateUserRequestHandler> _logger = NullLogger<CreateUserRequestHandler>.Instance;
    private readonly Mock<IApplicationDbContext> _dbContext = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_ValidRequestReturnResultFalse_SuccessResultWithCreatedUser(bool returnResult)
    {
        // arrange
        var expectedId = 1.ToGuid();
        var expectedPersonId = 2.ToGuid();
        Person? person = null;
        Setup(userId: expectedId, personId: expectedPersonId);
        _dbContext.Setup(x => x.People.Add(It.IsAny<Person>())).Callback<Person>(x => person = x);
        User? user = null;
        _dbContext.Setup(x => x.Users.Add(It.IsAny<User>())).Callback<User>(x => user = x);
        var handler = new CreateUserRequestHandler(logger: _logger, dbContext: _dbContext.Object);
        var request = new CreateUserRequest
        {
            Model = new CreateUser { Username = "username" },
            ReturnRepresentation = returnResult,
        };

        // act
        var result = await handler.Handle(request, TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        _dbContext.Verify(x => x.Users.Add(It.IsAny<User>()), Times.Once());
        _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once());
        result.Value.Should().NotBeNull();
        result.Value.Id.Should().Be(expectedId);
        person.Should().NotBeNull();
        person.Id.Should().Be(expectedPersonId);
        user.Should().NotBeNull();
        user.PersonId.Should().Be(expectedPersonId);
        _dbContext.Verify(x => x.People.Add(It.IsAny<Person>()), Times.Once());
        if (returnResult)
        {
            result.Value.Model.Should().NotBeNull();
            result.Value.Model.Username.Should().Be(request.Model.Username);
            result.Value.Model.PersonId.Should().Be(expectedPersonId);
            result.Value.Model.DisplayName.Should().BeNull(); // the new person is empty
        }
    }

    [Fact]
    public async Task Handle_UsernameExists_FailureResult()
    {
        // arrange
        var username = "username";
        Setup(usernameSeed: username);
        var handler = new CreateUserRequestHandler(logger: _logger, dbContext: _dbContext.Object);
        var request = new CreateUserRequest
        {
            Model = new CreateUser { Username = username },
        };

        // act
        var result = await handler.Handle(request, TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.UsernameExists);
        _dbContext.Verify(x => x.Users.Add(It.IsAny<User>()), Times.Never());
        _dbContext.Verify(x => x.People.Add(It.IsAny<Person>()), Times.Never());
        _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // some providers (e.g. sqlite) do not identify the violated constraint
    public async Task Handle_UsernameUniqueConstraintViolatedOnSave_ConflictFailureResult(bool constraintIdentified)
    {
        // arrange
        // simulates a concurrent request creating the same username after the existence check but before saving
        Setup();
        var exception = NewUniqueConstraintException(constraintIdentified ? [nameof(User.Username)] : null);
        _dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(exception);
        var handler = new CreateUserRequestHandler(logger: _logger, dbContext: _dbContext.Object);
        var request = new CreateUserRequest
        {
            Model = new CreateUser { Username = "username" },
        };

        // act
        var result = await handler.Handle(request, TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.UsernameExists);
    }

    [Fact]
    public async Task Handle_OtherUniqueConstraintViolatedOnSave_ExceptionNotHandled()
    {
        // arrange
        Setup();
        var exception = NewUniqueConstraintException([nameof(User.Id)]);
        _dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(exception);
        var handler = new CreateUserRequestHandler(logger: _logger, dbContext: _dbContext.Object);
        var request = new CreateUserRequest
        {
            Model = new CreateUser { Username = "username" },
        };

        // act
        var act = () => handler.Handle(request, TestContext.Current.CancellationToken);

        // assert
        await act.Should().ThrowExactlyAsync<UniqueConstraintException>();
    }

    private static UniqueConstraintException NewUniqueConstraintException(string[]? constraintProperties)
    {
        var exception = new UniqueConstraintException("unique constraint violated");
        // normally populated by the provider specific exception processor which is why the setter is not public
        typeof(UniqueConstraintException).GetProperty(nameof(UniqueConstraintException.ConstraintProperties))!.SetValue(exception, constraintProperties);
        return exception;
    }

    private void Setup(string? usernameSeed = null, Guid? userId = null, Guid? personId = null)
    {
        userId ??= Guid.CreateSequentialGuid(forSqlServer: false);
        personId ??= Guid.CreateSequentialGuid(forSqlServer: false);
        var users = new List<User>();
        if (usernameSeed != null) users.Add(new User { PersonId = Guid.CreateVersion7(), Username = usernameSeed });
        _dbContext.Setup(x => x.Users).ReturnsDbSet(users);
        _dbContext.Setup(x => x.People).ReturnsDbSet(new List<Person>());
        _dbContext.SetupSequence(x => x.CreateSequentialGuid()).Returns(userId.Value).Returns(personId.Value); // user, then person
    }
}
