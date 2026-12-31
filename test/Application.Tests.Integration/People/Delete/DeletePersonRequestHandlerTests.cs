using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.People.Delete;
using Desic.Application.People.Get;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.EmailAddresses;
using Desic.Infrastructure.Data.TestData.People;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.People.Delete;

public class DeletePersonRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly CurrentUser _administrator = new(Id: TestUsers.User01Active.Id, Username: TestUsers.User01Active.Username, Permissions: Permissions.All) { IsAdministrator = true };

    [Fact]
    public async Task Send_ContactWithContactDetails_PersonSoftDeletedAndContactDetailsUnchanged()
    {
        // arrange
        var id = TestPeople.GetId(TestPeople.FirstContactSequentialId); // seeded with an email address
        var emailAddresses = await EmailAddresses();
        emailAddresses.Should().ContainSingle().Which.DeletedOn.Should().BeNull();

        // act
        var result = await Delete(id);

        // assert
        result.IsSuccess.Should().BeTrue();
        (await Run(x => x.Send(new GetPersonByIdRequest { CurrentUser = _administrator, Id = id }, TestContext.Current.CancellationToken))).Error.Should().BeOfType<NotFoundError>();
        (await Load(x => x.People.IncludingDeletedUnchecked().SingleAsync(p => p.Id == id, TestContext.Current.CancellationToken))).DeletedOn.Should().NotBeNull(); // soft deleted, not erased
        (await EmailAddresses()).Should().BeEquivalentTo(emailAddresses); // every value, also when they were modified and deleted
        (await Delete(id)).Error.Should().BeOfType<NotFoundError>();

        Task<List<EmailAddress>> EmailAddresses() => Load(x => x.EmailAddresses.IncludingDeletedUnchecked().Where(e => e.PersonId == id).ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Send_PersonBelongsToUser_ConflictErrorAndNothingDeleted()
    {
        // arrange
        var id = TestUsers.User01Active.PersonId;

        // act
        var result = await Delete(id);

        // assert
        result.Error.Should().BeOfType<ConflictError>();
        (await Run(x => x.Send(new GetPersonByIdRequest { CurrentUser = _administrator, Id = id }, TestContext.Current.CancellationToken))).Value.EmailAddresses.Should().NotBeEmpty();
    }

    private Task<Result<Success>> Delete(Guid id) => Run(x => x.Send(new DeletePersonRequest { Id = id }, TestContext.Current.CancellationToken));

    private async Task<T> Load<T>(Func<IApplicationDbContext, Task<T>> query)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<IApplicationDbContext>());
    }

    // each request gets its own scope, as in the Api
    private async Task<T> Run<T>(Func<IMediator, Task<T>> send)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await send(scope.ServiceProvider.GetRequiredService<IMediator>());
    }
}
