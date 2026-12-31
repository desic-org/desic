using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Users.Create;
using Desic.Domain.People;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.TestData.People;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration;
using Desic.Testing.Integration.Db;
using DispatchR;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Users.Create;

public class CreateUserRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    [Fact]
    public async Task CreateUserRequestSend_InvalidUsername_ValidationErrorAndUserNotCreated()
    {
        // arrange
        const string username = "invalid username"; // contains space character
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var request = new CreateUserRequest { Model = new CreateUser { Username = username } };

        // act
        var result = await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        // validated by the ValidationBehavior mediator pipeline before reaching the handler
        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeOfType<ValidationError>().Which.Failures.Should().ContainKey(nameof(CreateUser.Username));
        var dbContext = ServiceProvider.GetRequiredService<IApplicationDbContext>();
        (await dbContext.Users.WhereNotDeleted().AnyAsync(x => x.Username == username, TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task CreateUserRequestSend_UsernameOfSoftDeletedUser_ConflictError()
    {
        // arrange
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var request = new CreateUserRequest { Model = new CreateUser { Username = TestUsers.User03DeletedInactive.Username } }; // exists (soft deleted) in seeded data

        // act
        var result = await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeOfType<ConflictError>();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateUserRequestSend_ExistingUsernameWithOtherCapitals_ConflictError(bool softDeleted)
    {
        // arrange
        var existing = softDeleted ? TestUsers.User03DeletedInactive : TestUsers.User01Active; // in seeded data, in lowercase
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var request = new CreateUserRequest { Model = new CreateUser { Username = existing.Username.ToUpperInvariant() } };

        // act
        var result = await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().BeOfType<ConflictError>();
    }

    [Fact]
    public async Task CreateUserRequestSend_ValidRequest_UserWithItsOwnPersonCreated()
    {
        // arrange
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var request = new CreateUserRequest { Model = new CreateUser { Username = "create-valid" } };

        // act
        var result = await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var user = await dbContext.Users.WhereNotDeleted().SingleAsync(x => x.Id == result.Value.Id, TestContext.Current.CancellationToken);
        user.PersonId.Should().NotBe(user.Id);
        var person = await dbContext.People.WhereNotDeleted().SingleAsync(x => x.Id == user.PersonId, TestContext.Current.CancellationToken);
        person.GivenName.Should().BeNull();
        person.FamilyName.Should().BeNull();
        person.DisplayName.Should().BeNull();
        (await OrphanPeopleCount(dbContext)).Should().Be(0);
    }

    [Fact]
    public async Task CreateUserRequestSend_ConcurrentRequestsWithSameUsername_OneSuccessAndOthersConflictError()
    {
        // arrange
        const int concurrentRequestCount = 5;
        const string username = "concurrent-username";

        // act
        var results = await Task.WhenAll(Enumerable.Range(0, concurrentRequestCount).Select(async _ =>
        {
            await using var scope = ServiceProvider.CreateAsyncScope(); // separate scope (and DbContext) per request
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            return await mediator.Send(request: new CreateUserRequest { Model = new CreateUser { Username = username } }, cancellationToken: TestContext.Current.CancellationToken);
        }));

        // assert
        results.Should().ContainSingle(x => x.IsSuccess);
        results.Where(x => !x.IsSuccess).Should().AllSatisfy(x => x.Error.Should().BeOfType<ConflictError>());
        (await OrphanPeopleCount(ServiceProvider.GetRequiredService<IApplicationDbContext>())).Should().Be(0); // the conflicting requests saved neither a user nor a person
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChanges_DuplicateUsername_UniqueConstraintExceptionWithUsernameConstraintProperty(bool otherCapitals)
    {
        // arrange
        // CreateUserRequestHandler relies on the provider specific exception processor identifying the violated username index
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var person = new Person { Id = dbContext.CreateSequentialGuid() }; // so the username is the only violation
        var username = TestUsers.User02Inactive.Username; // exists in seeded data, and not used by another test of this class
        var user = new User { Id = dbContext.CreateSequentialGuid(), Username = otherCapitals ? username.ToUpperInvariant() : username, PersonId = person.Id };
        // the audit values are filled in by the AuditingInterceptor when saving
        dbContext.People.Add(person);
        dbContext.Users.Add(user);

        // act
        var act = () => dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        var exception = await act.Should().ThrowAsync<UniqueConstraintException>();
        if (DbProvider == DbProvider.Sqlite)
        {
            // sqlite error messages do not identify the violated index, so the constraint properties may not be populated
            (exception.Which.ConstraintProperties is null || exception.Which.ConstraintProperties.Contains(nameof(User.Username))).Should().BeTrue();
        }
        else
        {
            exception.Which.ConstraintProperties.Should().Contain(nameof(User.Username));
        }
    }

    private static Task<int> OrphanPeopleCount(IApplicationDbContext dbContext)
        => dbContext.People.IncludingDeletedUnchecked().CountAsync(p => !TestPeople.ContactIds.Contains(p.Id) && !dbContext.Users.IncludingDeletedUnchecked().Any(u => u.PersonId == p.Id), TestContext.Current.CancellationToken);
}
