using AwesomeAssertions;
using Desic.Application.Common.Interfaces;
using Desic.Domain.People;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using EntityFramework.Exceptions.Common;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.People;

public class PersonPersistenceTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    [Fact]
    public async Task SaveChanges_UserWithItsOwnPerson_Saved()
    {
        // arrange
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var person = NewPerson(dbContext);
        dbContext.People.Add(person);
        dbContext.Users.Add(NewUser(dbContext, "person-own", person.Id));

        // act
        var saved = await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        saved.Should().BeGreaterThan(1);
    }

    [Fact]
    public async Task SaveChanges_SecondUserForTheSamePerson_UniqueConstraintException()
    {
        // arrange
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.Users.Add(NewUser(dbContext, "person-shared", TestUsers.User01Active.PersonId)); // the person of a seeded user

        // act
        var act = () => dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        await act.Should().ThrowAsync<UniqueConstraintException>();
    }

    [Fact]
    public async Task SaveChanges_PersonDoesNotExist_ReferenceConstraintException()
    {
        // arrange
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.Users.Add(NewUser(dbContext, "person-missing", dbContext.CreateSequentialGuid()));

        // act
        var act = () => dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // assert
        await act.Should().ThrowAsync<ReferenceConstraintException>();
    }

    // the audit values are filled in by the AuditingInterceptor when saving
    private static Person NewPerson(IApplicationDbContext dbContext) => new() { Id = dbContext.CreateSequentialGuid() };

    private static User NewUser(IApplicationDbContext dbContext, string username, Guid personId) => new() { Id = dbContext.CreateSequentialGuid(), Username = username, PersonId = personId };
}
