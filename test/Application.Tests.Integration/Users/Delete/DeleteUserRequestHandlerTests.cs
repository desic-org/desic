using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users.Access.AddRole;
using Desic.Application.Users.Create;
using Desic.Application.Users.Current;
using Desic.Application.Users.Delete;
using Desic.Application.Users.Get;
using Desic.Domain.Authorization;
using Desic.Domain.EmailAddresses;
using Desic.Domain.Labels;
using Desic.Domain.PhoneNumbers;
using Desic.Domain.Roles;
using Desic.Domain.UserIdentities;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Users.Delete;

public class DeleteUserRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly CurrentUser _administrator = new(Id: TestUsers.User01Active.Id, Username: TestUsers.User01Active.Username, Permissions: Permissions.All) { IsAdministrator = true };

    [Fact]
    public async Task Send_UserExists_SoftDeletedAndUsernameReserved()
    {
        // arrange
        const string username = "delete-exists";
        var id = (await Create(username)).Value.Id;

        // act
        var result = await Delete(id);

        // assert
        result.IsSuccess.Should().BeTrue();
        (await Run(x => x.Send(new GetUserByIdRequest { CurrentUser = TestCallers.Nobody, Id = id }, TestContext.Current.CancellationToken))).Error.Should().BeOfType<NotFoundError>();
        (await Delete(id)).Error.Should().BeOfType<NotFoundError>();
        (await Create(username)).Error.Should().BeOfType<ConflictError>();
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var stored = await dbContext.Users.IgnoreSoftDeleteFilter().SingleAsync(x => x.Id == id, TestContext.Current.CancellationToken);
        stored.Username.Should().Be(username);
        stored.IsDeleted.Should().BeTrue();
    }

    // the audit values record the actor of the host (the System label); the Api records the calling user, see CurrentUserAccessor
    [Fact]
    public async Task Send_UserHasPersonWithRows_PersonAndRowsSoftDeleted()
    {
        // arrange
        var id = (await Create("delete-person")).Value.Id;
        var otherId = (await Create("delete-person-other")).Value.Id;
        var personId = await PersonIdOf(id);
        var otherPersonId = await PersonIdOf(otherId);
        var (emailId, phoneId, deletedEmailId) = await AddContactDetails(personId, withDeletedEmail: true);
        var (otherEmailId, otherPhoneId, _) = await AddContactDetails(otherPersonId, withDeletedEmail: false);
        var deletedFirst = await Load(x => x.EmailAddresses.IgnoreSoftDeleteFilter().SingleAsync(e => e.Id == deletedEmailId, TestContext.Current.CancellationToken));
        deletedFirst.DeletedOn.Should().NotBeNull();

        // act
        var result = await Delete(id);

        // assert
        result.IsSuccess.Should().BeTrue();
        var ct = TestContext.Current.CancellationToken;
        var person = await Load(x => x.People.IgnoreSoftDeleteFilter().SingleAsync(p => p.Id == personId, ct));
        var email = await Load(x => x.EmailAddresses.IgnoreSoftDeleteFilter().SingleAsync(e => e.Id == emailId, ct));
        var phone = await Load(x => x.PhoneNumbers.IgnoreSoftDeleteFilter().SingleAsync(p => p.Id == phoneId, ct));
        foreach (var (deletedOn, deletedById) in new[] { (person.DeletedOn, person.DeletedById), (email.DeletedOn, email.DeletedById), (phone.DeletedOn, phone.DeletedById) })
        {
            deletedOn.Should().NotBeNull();
            deletedById.Should().Be(SystemLabels.System.Id);
        }

        var deletedAgain = await Load(x => x.EmailAddresses.IgnoreSoftDeleteFilter().SingleAsync(e => e.Id == deletedEmailId, ct));
        deletedAgain.DeletedOn.Should().Be(deletedFirst.DeletedOn);
        deletedAgain.ModifiedOn.Should().Be(deletedFirst.ModifiedOn);

        (await Load(x => x.People.IgnoreSoftDeleteFilter().SingleAsync(p => p.Id == otherPersonId, ct))).DeletedOn.Should().BeNull();
        (await Load(x => x.EmailAddresses.IgnoreSoftDeleteFilter().SingleAsync(e => e.Id == otherEmailId, ct))).DeletedOn.Should().BeNull();
        (await Load(x => x.PhoneNumbers.IgnoreSoftDeleteFilter().SingleAsync(p => p.Id == otherPhoneId, ct))).DeletedOn.Should().BeNull();
    }

    [Fact]
    public async Task Send_PersonWithoutRows_PersonSoftDeleted()
    {
        // arrange
        var id = (await Create("delete-person-no-rows")).Value.Id;
        var personId = await PersonIdOf(id);

        // act
        var result = await Delete(id);

        // assert
        result.IsSuccess.Should().BeTrue();
        (await Load(x => x.People.IgnoreSoftDeleteFilter().SingleAsync(p => p.Id == personId, TestContext.Current.CancellationToken))).DeletedOn.Should().NotBeNull();
    }

    [Fact]
    public async Task Send_LastAdministrator_ConflictErrorUntilAnotherCanSignIn()
    {
        // arrange
        var (userId, otherId) = (TestUsers.User04Active.Id, TestUsers.User05Active.Id);
        await MakeAdministrator(userId);

        // act and assert
        (await Delete(userId)).Error.Should().BeOfType<ConflictError>();
        await MakeAdministrator(otherId);
        (await Delete(userId)).IsSuccess.Should().BeTrue();
        (await Delete(otherId)).Error.Should().BeOfType<ConflictError>(); // the deleted one, who still has the role, doesn't count
    }

    private Task<Result<CreateUserResult>> Create(string username) => Run(x => x.Send(new CreateUserRequest { Model = new CreateUser { Username = username } }, TestContext.Current.CancellationToken));
    private Task<Result<Success>> Delete(Guid id) => Run(x => x.Send(new DeleteUserRequest { CurrentUser = _administrator, Id = id }, TestContext.Current.CancellationToken));

    private Task<Guid> PersonIdOf(Guid userId) => Load(x => x.Users.Where(u => u.Id == userId).Select(u => u.PersonId).SingleAsync(TestContext.Current.CancellationToken));

    private async Task<T> Load<T>(Func<IApplicationDbContext, Task<T>> query)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<IApplicationDbContext>());
    }

    // rows can only be saved together with a change to their person, so its display name changes with them; the extra email address is deleted again right away
    private async Task<(Guid EmailId, Guid PhoneId, Guid DeletedEmailId)> AddContactDetails(Guid personId, bool withDeletedEmail)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var person = await dbContext.People.AsTracking().SingleAsync(x => x.Id == personId, ct);
        person.DisplayName = "Contact Details";
        var email = new EmailAddress { Id = dbContext.CreateSequentialGuid(), PersonId = personId, Address = $"{personId}@example.com" };
        var phone = new PhoneNumber { Id = dbContext.CreateSequentialGuid(), PersonId = personId, Number = "+31612345678" };
        var deletedEmail = new EmailAddress { Id = dbContext.CreateSequentialGuid(), PersonId = personId, Address = $"deleted-{personId}@example.com" };
        dbContext.EmailAddresses.Add(email);
        dbContext.PhoneNumbers.Add(phone);
        if (withDeletedEmail) dbContext.EmailAddresses.Add(deletedEmail);
        await dbContext.SaveChangesAsync(ct);
        if (withDeletedEmail)
        {
            person.DisplayName = "Contact Details 2";
            dbContext.EmailAddresses.Remove(deletedEmail);
            await dbContext.SaveChangesAsync(ct);
        }

        return (email.Id, phone.Id, deletedEmail.Id);
    }

    // one who can sign in
    private async Task MakeAdministrator(Guid userId)
    {
        (await Run(x => x.Send(new AddUserRoleRequest { CurrentUser = _administrator, RoleId = SystemRoles.Administrator.Id, UserId = userId }, TestContext.Current.CancellationToken))).IsSuccess.Should().BeTrue();
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.UserIdentities.Add(new UserIdentity { Id = dbContext.CreateSequentialGuid(), Issuer = "https://issuer.test/", Subject = $"{userId}", UserId = userId });
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    // each request gets its own scope, as in the Api
    private async Task<T> Run<T>(Func<IMediator, Task<T>> send)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await send(scope.ServiceProvider.GetRequiredService<IMediator>());
    }
}
