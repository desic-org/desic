using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users;
using Desic.Application.Users.Register;
using Desic.Domain.People;
using Desic.Domain.UserIdentities;
using Desic.Domain.Users;
using Desic.Shared.Extensions;
using EntityFramework.Exceptions.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.Users.Register;

public class RegisterUserRequestHandlerTests
{
    private const string Username = "username";
    private static readonly ExternalIdentity _identity = new(Issuer: "https://issuer.test/", Subject: "subject");
    private readonly Mock<IApplicationDbContext> _dbContext = new();
    private readonly List<User> _users = [];
    private readonly List<Person> _people = [];
    private readonly List<UserIdentity> _userIdentities = [];

    public RegisterUserRequestHandlerTests()
    {
        _dbContext.Setup(x => x.Users).ReturnsDbSet(_users);
        _dbContext.Setup(x => x.People).ReturnsDbSet(_people);
        _dbContext.Setup(x => x.UserIdentities).ReturnsDbSet(_userIdentities);
        _dbContext.SetupSequence(x => x.CreateSequentialGuid()).Returns(1.ToGuid()).Returns(2.ToGuid()).Returns(3.ToGuid()); // user, person, identity
    }

    [Fact]
    public async Task Handle_ValidRequest_LinkedUserCreatedByItself()
    {
        // arrange
        User? user = null;
        Person? person = null;
        UserIdentity? userIdentity = null;
        _dbContext.Setup(x => x.Users.Add(It.IsAny<User>())).Callback<User>(x => user = x);
        _dbContext.Setup(x => x.People.Add(It.IsAny<Person>())).Callback<Person>(x => person = x);
        _dbContext.Setup(x => x.UserIdentities.Add(It.IsAny<UserIdentity>())).Callback<UserIdentity>(x => userIdentity = x);

        // act
        var result = await Handle();

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(1.ToGuid());
        result.Value.Username.Should().Be(Username);
        result.Value.PersonId.Should().Be(2.ToGuid());
        result.Value.DisplayName.Should().BeNull(); // the new person is empty
        user.Should().NotBeNull();
        user.IsActive.Should().BeTrue();
        user.CreatedById.Should().Be(user.Id);
        user.CreatedByName.Should().Be(Username);
        user.CreatedByTypeId.Should().Be(User.ClassEntityType.Id);
        user.ModifiedById.Should().Be(user.Id);
        person.Should().NotBeNull();
        person.Id.Should().Be(2.ToGuid()).And.Be(user.PersonId);
        person.CreatedById.Should().Be(user.Id);
        person.ModifiedById.Should().Be(user.Id);
        person.CreatedOn.Should().Be(user.CreatedOn).And.NotBe(default);
        userIdentity.Should().NotBeNull();
        userIdentity.UserId.Should().Be(user.Id);
        userIdentity.Issuer.Should().Be(_identity.Issuer);
        userIdentity.Subject.Should().Be(_identity.Subject);
        userIdentity.CreatedById.Should().Be(user.Id);
        userIdentity.CreatedOn.Should().Be(user.CreatedOn).And.NotBe(default);
        _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once());
    }

    [Fact]
    public async Task Handle_LoginAlreadyRegistered_ConflictFailureResult()
    {
        // arrange
        _userIdentities.Add(NewUserIdentity());

        // act
        var result = await Handle();

        // assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().BeOfType<ConflictError>();
        _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task Handle_UsernameExists_ConflictFailureResult()
    {
        // arrange
        _users.Add(new User { PersonId = Guid.CreateVersion7(), Username = Username });

        // act
        var result = await Handle();

        // assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().BeOfType<ConflictError>().Which.Message.Should().Contain(Username);
        _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ConcurrentRequestSavedFirst_ConflictFailureResult(bool sameLogin)
    {
        // arrange
        _dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Callback(() =>
            {
                if (sameLogin) _userIdentities.Add(NewUserIdentity());
                else _users.Add(new User { PersonId = Guid.CreateVersion7(), Username = Username });
            })
            .ThrowsAsync(new UniqueConstraintException("unique constraint violated"));

        // act
        var result = await Handle();

        // assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().BeOfType<ConflictError>();
    }

    [Fact]
    public async Task Handle_OtherUniqueConstraintViolatedOnSave_ExceptionNotHandled()
    {
        // arrange
        _dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new UniqueConstraintException("unique constraint violated"));

        // act
        var act = Handle;

        // assert
        await act.Should().ThrowExactlyAsync<UniqueConstraintException>();
    }

    private Task<Result<UserModel>> Handle()
    {
        var handler = new RegisterUserRequestHandler(logger: NullLogger<RegisterUserRequestHandler>.Instance, dbContext: _dbContext.Object, timeProvider: TimeProvider.System);
        return handler.Handle(new RegisterUserRequest { Identity = _identity, Model = new RegisterUser { Username = Username } }, TestContext.Current.CancellationToken);
    }

    private static UserIdentity NewUserIdentity() => new() { Issuer = _identity.Issuer, Subject = _identity.Subject };
}
