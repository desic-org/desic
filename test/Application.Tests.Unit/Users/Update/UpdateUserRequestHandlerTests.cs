using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users;
using Desic.Application.Users.Current;
using Desic.Application.Users.Update;
using Desic.Domain.People;
using Desic.Domain.Roles;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Desic.Shared.Extensions;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.Users.Update;

public class UpdateUserRequestHandlerTests
{
    private const string NewUsername = "username-new";
    private readonly Mock<IApplicationDbContext> _dbContext = new();
    private readonly User _user = new() { PersonId = Guid.CreateVersion7(), Id = 1.ToGuid(), Username = "username-old", Version = 10.ToGuid() };
    private readonly User _otherUser = new() { PersonId = Guid.CreateVersion7(), Id = 2.ToGuid(), Username = "username-other", Version = 20.ToGuid() };
    private readonly List<UserRole> _userRoles = [];

    public UpdateUserRequestHandlerTests()
    {
        _dbContext.Setup(x => x.Users).ReturnsDbSet([_user, _otherUser]);
        _dbContext.Setup(x => x.UserRoles).ReturnsDbSet(_userRoles);
        _dbContext.Setup(x => x.People).ReturnsDbSet([new Person { Id = _user.PersonId, DisplayName = "Display Name" }]);
    }

    [Fact]
    public async Task Handle_ValidRequest_UsernameChangedAndUserReturned()
    {
        // act
        var result = await Handle();

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(_user.Id);
        result.Value.Username.Should().Be(NewUsername);
        result.Value.PersonId.Should().Be(_user.PersonId);
        result.Value.DisplayName.Should().Be("Display Name");
        _user.Username.Should().Be(NewUsername);
        VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Handle_SameUsername_Success() // not a conflict with itself
        => (await Handle(username: _user.Username)).IsSuccess.Should().BeTrue();

    [Fact]
    public async Task Handle_UserDoesNotExist_NotFoundError()
    {
        (await Handle(id: 3.ToGuid())).Error.Should().BeOfType<NotFoundError>();
        VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Handle_OtherVersion_VersionMismatchErrorAndNotChanged()
    {
        (await Handle(version: 11.ToGuid())).Error.Should().BeOfType<VersionMismatchError>();
        _user.Username.Should().NotBe(NewUsername);
        VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Handle_UsernameOfOtherUser_ConflictError()
    {
        (await Handle(username: _otherUser.Username)).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.UsernameExists);
        VerifySaved(Times.Never());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_UserIsAdministrator_OnlyAllowedForAdministrators(bool byAdministrator)
    {
        // arrange
        _userRoles.Add(new UserRole { RoleId = SystemRoles.Administrator.Id, UserId = _user.Id });

        // act
        var result = await Handle(byAdministrator: byAdministrator);

        // assert
        result.IsSuccess.Should().Be(byAdministrator);
        if (!byAdministrator) result.Error.Should().BeOfType<PermissionRequiredError>();
        VerifySaved(byAdministrator ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task Handle_ChangedByConcurrentRequestBeforeSaving_VersionMismatchError()
    {
        _dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new DbUpdateConcurrencyException());
        (await Handle()).Error.Should().BeOfType<VersionMismatchError>();
    }

    [Fact]
    public async Task Handle_UsernameTakenByConcurrentRequestBeforeSaving_ConflictError()
    {
        _dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new UniqueConstraintException());
        (await Handle()).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.UsernameExists);
    }

    private Task<Result<UserModel>> Handle(Guid? id = null, string username = NewUsername, Guid? version = null, bool byAdministrator = false)
    {
        var request = new UpdateUserRequest
        {
            CurrentUser = new CurrentUser(Id: 4.ToGuid(), Username: "current", Permissions: new HashSet<string>()) { IsAdministrator = byAdministrator },
            Id = id ?? _user.Id,
            Model = new UpdateUser { Username = username },
            Version = version ?? _user.Version,
        };
        return new UpdateUserRequestHandler(logger: NullLogger<UpdateUserRequestHandler>.Instance, dbContext: _dbContext.Object).Handle(request, TestContext.Current.CancellationToken);
    }

    private void VerifySaved(Times times) => _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), times);
}
