using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users.Current;
using Desic.Application.Users.Disable;
using Desic.Application.Users.Enable;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Domain.UserIdentities;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.Users.Disable;

public class DisableAndEnableUserRequestHandlerTests
{
    private static readonly CurrentUser _administrator = new(Id: Guid.CreateVersion7(), Username: "administrator", Permissions: Permissions.All) { IsAdministrator = true };
    private static readonly CurrentUser _notAdministrator = new(Id: Guid.CreateVersion7(), Username: "not-administrator", Permissions: Permissions.All);

    private readonly Mock<IApplicationDbContext> _dbContext = new();
    private readonly List<UserIdentity> _userIdentities = [];
    private readonly List<UserRole> _userRoles = [];
    private readonly List<User> _users = [];

    public DisableAndEnableUserRequestHandlerTests()
    {
        _dbContext.Setup(x => x.UserIdentities).ReturnsDbSet(_userIdentities);
        _dbContext.Setup(x => x.UserRoles).ReturnsDbSet(_userRoles);
        _dbContext.Setup(x => x.Users).ReturnsDbSet(_users);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)] // no change
    [InlineData(true, false)]
    [InlineData(true, true)] // no change
    public async Task Handle_UserExists_ChangedOnlyIfNecessary(bool enable, bool isActive)
    {
        // arrange
        var user = AddUser(isActive: isActive);

        // act
        var result = await Handle(enable, _notAdministrator, user.Id); // there is no administrator, which doesn't matter for other users

        // assert
        result.IsSuccess.Should().BeTrue();
        user.IsActive.Should().Be(enable);
        VerifySaved(isActive == enable ? Times.Never() : Times.Once());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_UserDoesNotExist_NotFoundError(bool enable)
        => (await Handle(enable, _administrator, Guid.CreateVersion7())).Error.Should().BeOfType<NotFoundError>();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_UserIsAdministrator_OnlyAllowedForAdministrators(bool enable)
    {
        // arrange
        AddUser(isAdministrator: true); // so the user is not the last one
        var user = AddUser(isActive: !enable, isAdministrator: true);

        // act and assert
        (await Handle(enable, _notAdministrator, user.Id)).Error.Should().BeOfType<PermissionRequiredError>();
        user.IsActive.Should().Be(!enable);
        (await Handle(enable, _administrator, user.Id)).IsSuccess.Should().BeTrue();
        user.IsActive.Should().Be(enable);
    }

    [Theory]
    [InlineData(false, true)] // disabled
    [InlineData(true, false)] // no login
    public async Task Disable_OtherAdministratorCantSignIn_ConflictError(bool otherIsActive, bool otherHasLogin)
    {
        // arrange
        var user = AddUser(isAdministrator: true);
        AddUser(isActive: otherIsActive, isAdministrator: true, hasLogin: otherHasLogin);

        // act and assert
        (await Handle(enable: false, _administrator, user.Id)).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.LastAdministrator);
        user.IsActive.Should().BeTrue();
        VerifySaved(Times.Never());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_ChangedByConcurrentRequestBeforeSaving_ConflictError(bool enable)
    {
        var user = AddUser(isActive: !enable);
        _dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new DbUpdateConcurrencyException());
        (await Handle(enable, _administrator, user.Id)).Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.ChangedConcurrently);
    }

    private User AddUser(bool isActive = true, bool isAdministrator = false, bool hasLogin = true)
    {
        var user = new User { PersonId = Guid.CreateVersion7(), Id = Guid.CreateVersion7(), IsActive = isActive, Username = "username" };
        _users.Add(user);
        if (hasLogin) _userIdentities.Add(new UserIdentity { Issuer = "issuer", Subject = $"{user.Id}", UserId = user.Id });
        if (isAdministrator) _userRoles.Add(new UserRole { RoleId = SystemRoles.Administrator.Id, UserId = user.Id });
        return user;
    }

    private Task<Result<Success>> Handle(bool enable, CurrentUser currentUser, Guid id) => enable
        ? new EnableUserRequestHandler(NullLogger<EnableUserRequestHandler>.Instance, _dbContext.Object).Handle(new EnableUserRequest { CurrentUser = currentUser, Id = id }, TestContext.Current.CancellationToken)
        : new DisableUserRequestHandler(NullLogger<DisableUserRequestHandler>.Instance, _dbContext.Object).Handle(new DisableUserRequest { CurrentUser = currentUser, Id = id }, TestContext.Current.CancellationToken);

    private void VerifySaved(Times times) => _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), times);
}
