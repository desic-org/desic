using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users;
using Desic.Application.Users.Register;
using Desic.Domain.UserIdentities;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Users.Register;

public class RegisterUserRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private const string Issuer = "https://issuer.test/";

    [Fact]
    public async Task RegisterUserRequestSend_ValidRequest_UserAndLinkedIdentityCreatedByTheUser()
    {
        // act
        var result = await Send(subject: "valid-subject", username: "register-valid");

        // assert
        result.IsSuccess.Should().BeTrue();
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var identity = await dbContext.UserIdentities.SingleAsync(x => x.Issuer == Issuer && x.Subject == "valid-subject", TestContext.Current.CancellationToken);
        identity.UserId.Should().Be(result.Value.Id);
        identity.CreatedById.Should().Be(result.Value.Id);
        var user = await dbContext.Users.SingleAsync(x => x.Id == result.Value.Id, TestContext.Current.CancellationToken);
        user.CreatedById.Should().Be(user.Id);
        user.CreatedByTypeId.Should().Be(User.ClassEntityType.Id); // not the actor from the AuditingInterceptor
        var person = await dbContext.People.SingleAsync(x => x.Id == user.PersonId, TestContext.Current.CancellationToken);
        person.CreatedById.Should().Be(user.Id);
        person.CreatedByTypeId.Should().Be(User.ClassEntityType.Id);
        person.ModifiedById.Should().Be(user.Id);
    }

    [Fact]
    public async Task RegisterUserRequestSend_LoginOfSoftDeletedUser_ConflictErrorAndUserNotCreated()
    {
        // arrange
        const string subject = "deleted-user-subject";
        const string username = "register-after-delete";
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.UserIdentities.Add(new UserIdentity { Id = dbContext.CreateSequentialGuid(), Issuer = Issuer, Subject = subject, UserId = TestUsers.User03DeletedInactive.Id });
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act
        var result = await Send(subject: subject, username: username);

        // assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeOfType<ConflictError>();
        (await dbContext.Users.AnyAsync(x => x.Username == username, TestContext.Current.CancellationToken)).Should().BeFalse();
        (await OrphanPeopleCount(dbContext)).Should().Be(0);
    }

    [Theory]
    [InlineData(true)] // the same login choosing different usernames
    [InlineData(false)] // different logins choosing the same username
    public async Task RegisterUserRequestSend_ConcurrentConflictingRequests_OneSuccessAndOthersConflictError(bool sameLogin)
    {
        // act
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => sameLogin
            ? Send(subject: "concurrent-subject", username: $"concurrent-login-{i}")
            : Send(subject: $"concurrent-username-{i}", username: "concurrent-username")));

        // assert
        results.Should().ContainSingle(x => x.IsSuccess);
        results.Where(x => !x.IsSuccess).Should().AllSatisfy(x => x.Error.Should().BeOfType<ConflictError>());
        await using var scope = ServiceProvider.CreateAsyncScope();
        (await OrphanPeopleCount(scope.ServiceProvider.GetRequiredService<IApplicationDbContext>())).Should().Be(0); // the conflicting requests saved neither a user nor a person
    }

    private async Task<Result<UserModel>> Send(string subject, string username)
    {
        await using var scope = ServiceProvider.CreateAsyncScope(); // separate scope (and DbContext) per request
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var request = new RegisterUserRequest { Identity = new ExternalIdentity(Issuer: Issuer, Subject: subject), Model = new RegisterUser { Username = username } };
        return await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);
    }

    private static Task<int> OrphanPeopleCount(IApplicationDbContext dbContext)
        => dbContext.People.IgnoreSoftDeleteFilter().CountAsync(p => !dbContext.Users.IgnoreSoftDeleteFilter().Any(u => u.PersonId == p.Id), TestContext.Current.CancellationToken);
}
