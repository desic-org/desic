using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Extensions;
using Desic.Domain.Labels;
using Desic.Domain.People;
using Desic.Domain.RolePermissions;
using Desic.Domain.Roles;
using Desic.Domain.UserIdentities;
using Desic.Domain.UserPermissions;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Users.Current;

public class GetCurrentUserRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private const string Issuer = "https://issuer.test/";

    [Fact]
    public async Task GetCurrentUserRequestSend_ActiveUser_User()
    {
        // arrange
        var user = TestUsers.User01Active;
        await Link("active", user);

        // act
        var result = await Send("active");

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(user.Id);
        result.Value.Username.Should().Be(user.Username);
        result.Value.Permissions.Should().BeEmpty();
        result.Value.PersonId.Should().Be(user.PersonId);
        result.Value.LoginId.Should().NotBe(Guid.Empty);
        result.Value.LoginProfileHash.Should().BeNull(); // identities that no profile was applied to
        result.Value.LoginProfileTokenIssuedOn.Should().BeNull();
    }

    [Fact]
    public async Task GetCurrentUserRequestSend_LoginWithAppliedProfile_LoginAndProfileValues()
    {
        // arrange
        var issuedOn = new DateTime(2026, 5, 6, 7, 8, 9, DateTimeKind.Utc);
        await Link("applied", TestUsers.User01Active, profileHash: new string('h', UserIdentity.MaxLengthProfileHash), profileTokenIssuedOn: issuedOn);

        // act
        var result = await Send("applied");

        // assert
        result.Value.LoginProfileHash.Should().Be(new string('h', UserIdentity.MaxLengthProfileHash));
        result.Value.LoginProfileTokenIssuedOn.Should().Be(issuedOn);
    }

    // soft deleted records must never grant anything
    [Theory]
    [InlineData(nameof(UserPermission), Permissions.Countries.Read)]
    [InlineData(nameof(RolePermission), Permissions.Users.Read)]
    [InlineData(nameof(UserRole), Permissions.Users.Read)]
    [InlineData(nameof(Role), Permissions.Users.Read)] // the records linking it to the user and its permissions remain
    public async Task GetCurrentUserRequestSend_GrantSoftDeleted_OnlyOtherPermissionLeft(string deleted, string expected)
    {
        // arrange
        var subject = $"deleted-{deleted}";
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var user = await AddUser(dbContext, subject);
        var role = new Role { Id = dbContext.CreateSequentialGuid(), Name = subject };
        var rolePermission = new RolePermission { Id = dbContext.CreateSequentialGuid(), RoleId = role.Id, Permission = Permissions.Countries.Read };
        var userRole = new UserRole { Id = dbContext.CreateSequentialGuid(), RoleId = role.Id, UserId = user.Id };
        var userPermission = new UserPermission { Id = dbContext.CreateSequentialGuid(), UserId = user.Id, Permission = Permissions.Users.Read };
        dbContext.Roles.Add(role);
        dbContext.RolePermissions.Add(rolePermission);
        dbContext.UserRoles.Add(userRole);
        dbContext.UserPermissions.Add(userPermission);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        (await Send(subject)).Value.Permissions.Should().BeEquivalentTo(Permissions.Countries.Read, Permissions.Users.Read);

        // act
        var entity = new SoftDeletableEntity[] { role, rolePermission, userRole, userPermission }.Single(x => x.GetType().Name == deleted);
        entity.SetDeletedAndModifiedBy(SystemLabels.System, on: DateTime.UtcNow);
        if (entity == rolePermission) role.Version = Guid.NewGuid(); // covers its permissions, so it has to change with them
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        (await Send(subject)).Value.Permissions.Should().Equal(expected);
    }

    [Fact]
    public async Task GetCurrentUserRequestSend_AdministratorRoleGivenAndTakenAway_AllThenNoPermissions()
    {
        // arrange
        const string subject = "administrator";
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var user = await AddUser(dbContext, subject);
        var userRole = new UserRole { Id = dbContext.CreateSequentialGuid(), RoleId = SystemRoles.Administrator.Id, UserId = user.Id };
        dbContext.UserRoles.Add(userRole);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        (await Send(subject)).Value.Permissions.Should().BeEquivalentTo(Permissions.All);

        // act
        userRole.SetDeletedAndModifiedBy(SystemLabels.System, on: DateTime.UtcNow);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        (await Send(subject)).Value.Permissions.Should().BeEmpty();
    }

    [Fact]
    public async Task GetCurrentUserRequestSend_InactiveUser_UserNotActiveError()
    {
        await Link("inactive", TestUsers.User02Inactive);
        (await Send("inactive")).Error.Should().BeOfType<UserNotActiveError>();
    }

    [Fact]
    public async Task GetCurrentUserRequestSend_SoftDeletedUser_UserNotActiveError()
    {
        // arrange: not disabled, so that only the deletion can be the reason
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var user = await AddUser(dbContext, "deleted");
        (await Send("deleted")).IsSuccess.Should().BeTrue();
        dbContext.Users.Remove(user);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act
        var result = await Send("deleted");

        // assert
        user.IsActive.Should().BeTrue();
        user.DeletedOn.Should().NotBeNull();
        result.Error.Should().BeOfType<UserNotActiveError>();
    }

    [Fact]
    public async Task GetCurrentUserRequestSend_SubjectLinkedForAnotherIssuer_UserNotRegisteredError()
    {
        await Link("another-issuer", TestUsers.User01Active);
        (await Send("another-issuer", issuer: "https://another-issuer.test/")).Error.Should().BeOfType<UserNotRegisteredError>();
    }

    private static async Task<User> AddUser(IApplicationDbContext dbContext, string subject)
    {
        var person = new Person { Id = dbContext.CreateSequentialGuid() };
        var user = new User { Id = dbContext.CreateSequentialGuid(), Username = $"user-{subject}", PersonId = person.Id };
        dbContext.People.Add(person);
        dbContext.Users.Add(user);
        dbContext.UserIdentities.Add(new UserIdentity { Id = dbContext.CreateSequentialGuid(), Issuer = Issuer, Subject = subject, UserId = user.Id });
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return user;
    }

    private async Task Link(string subject, User user, string? profileHash = null, DateTime? profileTokenIssuedOn = null)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.UserIdentities.Add(new UserIdentity { Id = dbContext.CreateSequentialGuid(), Issuer = Issuer, Subject = subject, UserId = user.Id, ProfileHash = profileHash, ProfileTokenIssuedOn = profileTokenIssuedOn });
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<Result<CurrentUser>> Send(string subject, string issuer = Issuer)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        return await mediator.Send(new GetCurrentUserRequest { Identity = new ExternalIdentity(Issuer: issuer, Subject: subject) }, TestContext.Current.CancellationToken);
    }
}
