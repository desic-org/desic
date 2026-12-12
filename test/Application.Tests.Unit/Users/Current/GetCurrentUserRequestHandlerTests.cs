using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Desic.Domain.UserIdentities;
using Desic.Domain.UserPermissions;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.Users.Current;

public class GetCurrentUserRequestHandlerTests
{
    private static readonly ExternalIdentity _identity = new(Issuer: "https://issuer.test/", Subject: "subject");

    [Fact]
    public async Task Handle_ActiveUser_User()
    {
        // arrange
        var user = new User { PersonId = Guid.CreateVersion7(), Id = Guid.CreateVersion7(), Username = "username" };

        // act
        var result = await Handle(user);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(user.Id);
        result.Value.Username.Should().Be(user.Username);
        result.Value.Permissions.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_RolesAndDirectPermissions_PermissionsOfBothWithoutUnknownOnes()
    {
        // arrange
        var user = new User { PersonId = Guid.CreateVersion7(), Id = Guid.CreateVersion7(), Username = "username" };
        var role1 = new Role { Id = Guid.CreateVersion7(), Name = "role1" };
        var role2 = new Role { Id = Guid.CreateVersion7(), Name = "role2" };
        var otherRole = new Role { Id = Guid.CreateVersion7(), Name = "other" };

        // act
        var result = await Handle(user,
            roles: [role1, role2, otherRole],
            userRoles: [new UserRole { RoleId = role1.Id, UserId = user.Id }, new UserRole { RoleId = role2.Id, UserId = user.Id }, new UserRole { RoleId = otherRole.Id, UserId = Guid.CreateVersion7() }],
            rolePermissions:
            [
                new RolePermission { RoleId = role1.Id, Permission = Permissions.Countries.Read },
                new RolePermission { RoleId = role2.Id, Permission = Permissions.Countries.Read },
                new RolePermission { RoleId = role2.Id, Permission = Permissions.EntityTypes.Read },
                new RolePermission { RoleId = role2.Id, Permission = "no-longer.exists" },
                new RolePermission { RoleId = otherRole.Id, Permission = Permissions.Roles.Manage },
            ],
            userPermissions: [new UserPermission { UserId = user.Id, Permission = Permissions.Users.Read }, new UserPermission { UserId = Guid.CreateVersion7(), Permission = Permissions.Users.Create }]);

        // assert
        result.Value.Permissions.Should().BeEquivalentTo(Permissions.Countries.Read, Permissions.EntityTypes.Read, Permissions.Users.Read);
        result.Value.HasPermission(Permissions.Users.Read).Should().BeTrue();
        result.Value.HasPermission(Permissions.Users.Create).Should().BeFalse();
        result.Value.IsAdministrator.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_EveryPermissionGivenDirectly_NotAdministrator()
    {
        // arrange
        var user = new User { PersonId = Guid.CreateVersion7(), Id = Guid.CreateVersion7(), Username = "username" };

        // act
        var result = await Handle(user, userPermissions: [.. Permissions.All.Select(x => new UserPermission { UserId = user.Id, Permission = x })]);

        // assert
        result.Value.Permissions.Should().BeEquivalentTo(Permissions.All);
        result.Value.IsAdministrator.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_Administrator_AllPermissions()
    {
        // arrange
        var user = new User { PersonId = Guid.CreateVersion7(), Id = Guid.CreateVersion7(), Username = "username" };

        // act
        var result = await Handle(user, roles: [SystemRoles.Administrator.ToEntity()], userRoles: [new UserRole { RoleId = SystemRoles.Administrator.Id, UserId = user.Id }]);

        // assert
        result.Value.Permissions.Should().BeEquivalentTo(Permissions.All);
        result.Value.IsAdministrator.Should().BeTrue();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)] // deleted without being disabled first
    public async Task Handle_InactiveOrDeletedUser_UserNotActiveError(bool isActive, bool isDeleted)
    {
        // arrange
        var user = new User { PersonId = Guid.CreateVersion7(), Id = Guid.CreateVersion7(), Username = "username", IsActive = isActive, DeletedOn = isDeleted ? DateTime.UtcNow : null };

        // act
        var result = await Handle(user);

        // assert
        result.Error.Should().BeOfType<UserNotActiveError>();
    }

    [Fact]
    public async Task Handle_LoginWithAppliedProfile_PersonLoginAndProfileValues()
    {
        // arrange
        var user = new User { PersonId = Guid.CreateVersion7(), Id = Guid.CreateVersion7(), Username = "username" };
        var issuedOn = new DateTime(2026, 5, 6, 7, 8, 9, DateTimeKind.Utc);
        var identity = new UserIdentity { Id = Guid.CreateVersion7(), Issuer = _identity.Issuer, Subject = _identity.Subject, UserId = user.Id, ProfileHash = "a-hash", ProfileTokenIssuedOn = issuedOn };

        // act
        var result = await Handle(user, identity: identity);

        // assert
        result.Value.PersonId.Should().Be(user.PersonId);
        result.Value.LoginId.Should().Be(identity.Id);
        result.Value.LoginProfileHash.Should().Be("a-hash");
        result.Value.LoginProfileTokenIssuedOn.Should().Be(issuedOn);
    }

    [Fact]
    public async Task Handle_LoginWithoutAppliedProfile_ProfileValuesNull()
    {
        // arrange
        var user = new User { PersonId = Guid.CreateVersion7(), Id = Guid.CreateVersion7(), Username = "username" };

        // act
        var result = await Handle(user);

        // assert
        result.Value.PersonId.Should().Be(user.PersonId);
        result.Value.LoginProfileHash.Should().BeNull();
        result.Value.LoginProfileTokenIssuedOn.Should().BeNull();
    }

    // the hash is an unsalted hash of personal data and the user is logged
    [Fact]
    public void ToString_LoginProfileHashSet_ShowsOnlyThatItIsSet()
    {
        // arrange
        var user = new CurrentUser(Guid.CreateVersion7(), "username", new HashSet<string>()) { LoginProfileHash = "secret-hash-value" };

        // act
        var text = user.ToString();

        // assert
        text.Should().NotContain("secret-hash-value");
        text.Should().Contain("LoginProfileHash = set").And.Contain("Username = username");
        (user with { LoginProfileHash = null }).ToString().Should().Contain("LoginProfileHash = not set");
    }

    [Fact]
    public async Task Handle_LoginNotLinked_UserNotRegisteredError() => (await Handle(user: null)).Error.Should().BeOfType<UserNotRegisteredError>();

    private static Task<Result<CurrentUser>> Handle(User? user, Role[]? roles = null, UserRole[]? userRoles = null, RolePermission[]? rolePermissions = null, UserPermission[]? userPermissions = null, UserIdentity? identity = null)
    {
        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.Setup(x => x.Users).ReturnsDbSet(user == null ? [] : [user]);
        dbContext.Setup(x => x.UserIdentities).ReturnsDbSet(user == null ? [] : [identity ?? new UserIdentity { Issuer = _identity.Issuer, Subject = _identity.Subject, UserId = user.Id }]);
        dbContext.Setup(x => x.Roles).ReturnsDbSet(roles ?? []);
        dbContext.Setup(x => x.UserRoles).ReturnsDbSet(userRoles ?? []);
        dbContext.Setup(x => x.RolePermissions).ReturnsDbSet(rolePermissions ?? []);
        dbContext.Setup(x => x.UserPermissions).ReturnsDbSet(userPermissions ?? []);
        var handler = new GetCurrentUserRequestHandler(NullLogger<GetCurrentUserRequestHandler>.Instance, dbContext.Object);
        return handler.Handle(new GetCurrentUserRequest { Identity = _identity }, TestContext.Current.CancellationToken);
    }
}
