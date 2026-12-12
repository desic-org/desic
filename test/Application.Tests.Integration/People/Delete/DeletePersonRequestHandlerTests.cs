using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.People.Delete;
using Desic.Application.People.Get;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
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
    public async Task Send_ContactWithContactDetails_PersonAndRowsSoftDeleted()
    {
        // arrange
        var id = TestPeople.GetId(TestPeople.FirstContactSequentialId); // seeded with an email address
        (await Count(x => x.EmailAddresses.Where(e => e.PersonId == id).CountAsync(TestContext.Current.CancellationToken))).Should().BePositive();

        // act
        var result = await Delete(id);

        // assert
        result.IsSuccess.Should().BeTrue();
        (await Run(x => x.Send(new GetPersonByIdRequest { CurrentUser = _administrator, Id = id }, TestContext.Current.CancellationToken))).Error.Should().BeOfType<NotFoundError>();
        (await Count(x => x.EmailAddresses.Where(e => e.PersonId == id).CountAsync(TestContext.Current.CancellationToken))).Should().Be(0);
        (await Count(x => x.EmailAddresses.IgnoreSoftDeleteFilter().Where(e => e.PersonId == id && e.DeletedOn != null).CountAsync(TestContext.Current.CancellationToken))).Should().BePositive(); // soft deleted, not erased
        (await Delete(id)).Error.Should().BeOfType<NotFoundError>();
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

    private async Task<int> Count(Func<IApplicationDbContext, Task<int>> query)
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
