using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.People;
using Desic.Application.People.Create;
using Desic.Application.People.UpdateContactDetails;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.People.UpdateContactDetails;

// the namespace has the name of the type
using UpdateContactDetails = Desic.Application.People.UpdateContactDetails.UpdateContactDetails;

public class UpdateContactDetailsRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly CurrentUser _administrator = new(Id: TestUsers.User01Active.Id, Username: TestUsers.User01Active.Username, Permissions: Permissions.All) { IsAdministrator = true };

    [Fact]
    public async Task Send_RowsReplaced_RemovedRowsSoftDeletedAndKeptRowsKeepTheirIdsAndVersionChanged()
    {
        // arrange
        var created = await Create("Details Replace");
        var first = await Update(created, new UpdateContactDetails
        {
            EmailAddresses = [new UpdateEmailAddress { Address = "keep@x.test", IsPrimary = true }, new UpdateEmailAddress { Address = "drop@x.test" }, new UpdateEmailAddress { Address = "case@x.test" }],
            PhoneNumbers = [new UpdatePhoneNumber { Number = "+15550100001", IsPrimary = true }, new UpdatePhoneNumber { Number = "+15550100002" }],
        });
        first.IsSuccess.Should().BeTrue();
        var keptId = first.Value.EmailAddresses!.Single(x => x.Address == "keep@x.test").Id;
        var droppedId = first.Value.EmailAddresses!.Single(x => x.Address == "drop@x.test").Id;
        var caseId = first.Value.EmailAddresses!.Single(x => x.Address == "case@x.test").Id;
        var phoneKeptId = first.Value.PhoneNumbers!.Single(x => x.Number == "+15550100001").Id;
        var phoneDroppedId = first.Value.PhoneNumbers!.Single(x => x.Number == "+15550100002").Id;

        // act: the primary moves, one address and one number are removed, and one address changes case
        var second = await Update(first.Value, new UpdateContactDetails
        {
            EmailAddresses = [new UpdateEmailAddress { Address = "keep@x.test" }, new UpdateEmailAddress { Address = "Case@x.test", IsPrimary = true }],
            PhoneNumbers = [new UpdatePhoneNumber { Number = "+15550100001", IsPrimary = true }],
        });

        // assert
        second.IsSuccess.Should().BeTrue();
        second.Value.Version.Should().NotBe(first.Value.Version);
        second.Value.EmailAddresses!.Select(x => (x.Address, x.IsPrimary)).Should().Equal(("Case@x.test", true), ("keep@x.test", false));
        second.Value.EmailAddresses!.Single(x => x.Address == "keep@x.test").Id.Should().Be(keptId);
        second.Value.EmailAddresses!.Single(x => x.Address == "Case@x.test").Id.Should().NotBe(caseId); // another case is another row
        second.Value.PhoneNumbers!.Should().ContainSingle().Which.Id.Should().Be(phoneKeptId);
        var stored = await Query(x => x.EmailAddresses.WhereNotDeleted().Where(e => e.PersonId == created.Id).ToListAsync(TestContext.Current.CancellationToken));
        stored.Select(x => x.Address).Should().BeEquivalentTo("keep@x.test", "Case@x.test"); // the default filter hides the removed rows
        var storedIncludingDeleted = await Query(x => x.EmailAddresses.IncludingDeletedUnchecked().Where(e => e.PersonId == created.Id).ToListAsync(TestContext.Current.CancellationToken));
        storedIncludingDeleted.Where(x => x.DeletedOn != null).Select(x => x.Id).Should().BeEquivalentTo([droppedId, caseId]); // soft deleted, not erased
        storedIncludingDeleted.Single(x => x.Id == keptId).DeletedOn.Should().BeNull();
        var phonesIncludingDeleted = await Query(x => x.PhoneNumbers.IncludingDeletedUnchecked().Where(e => e.PersonId == created.Id).ToListAsync(TestContext.Current.CancellationToken));
        phonesIncludingDeleted.Single(x => x.DeletedOn != null).Id.Should().Be(phoneDroppedId);
    }

    [Fact]
    public async Task Send_SameValuesAgainWithTheNewVersion_NothingChangedAndVersionKept()
    {
        // arrange
        var created = await Create("Details Twice");
        var details = new UpdateContactDetails { EmailAddresses = [new UpdateEmailAddress { Address = "twice@x.test", IsPrimary = true }], PhoneNumbers = [new UpdatePhoneNumber { Number = "+15550100003", IsPrimary = true }] };
        var first = await Update(created, details);

        // act
        var second = await Update(first.Value, details);

        // assert
        second.IsSuccess.Should().BeTrue();
        second.Value.Version.Should().Be(first.Value.Version);
        second.Value.Should().BeEquivalentTo(first.Value);
    }

    [Fact]
    public async Task Send_ValuesThatWereRemovedBefore_AddedAgain()
    {
        // arrange
        var created = await Create("Details Again");
        var details = new UpdateContactDetails { EmailAddresses = [new UpdateEmailAddress { Address = "again@x.test", IsPrimary = true }], PhoneNumbers = [new UpdatePhoneNumber { Number = "+15550100004", IsPrimary = true }] };
        var first = await Update(created, details);
        var removed = await Update(first.Value, new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [] });

        // act
        var result = await Update(removed.Value, details);

        // assert
        result.IsSuccess.Should().BeTrue();
        var emailAddress = (await Query(x => x.EmailAddresses.WhereNotDeleted().Where(e => e.PersonId == created.Id).ToListAsync(TestContext.Current.CancellationToken))).Should().ContainSingle().Which;
        emailAddress.Address.Should().Be("again@x.test");
        emailAddress.Id.Should().NotBe(first.Value.EmailAddresses!.Single().Id); // the removed one stays removed
        var phoneNumber = (await Query(x => x.PhoneNumbers.WhereNotDeleted().Where(p => p.PersonId == created.Id).ToListAsync(TestContext.Current.CancellationToken))).Should().ContainSingle().Which;
        phoneNumber.Number.Should().Be("+15550100004");
        phoneNumber.Id.Should().NotBe(first.Value.PhoneNumbers!.Single().Id);
    }

    [Fact]
    public async Task Send_OutdatedVersion_VersionMismatchErrorAndFirstChangeKept()
    {
        // arrange
        var created = await Create("Details Outdated");
        (await Update(created, new UpdateContactDetails { EmailAddresses = [new UpdateEmailAddress { Address = "first@x.test", IsPrimary = true }], PhoneNumbers = [] })).IsSuccess.Should().BeTrue();

        // act
        var result = await Update(created, new UpdateContactDetails { EmailAddresses = [new UpdateEmailAddress { Address = "second@x.test", IsPrimary = true }], PhoneNumbers = [] });

        // assert
        result.Error.Should().BeOfType<VersionMismatchError>();
        (await Query(x => x.EmailAddresses.WhereNotDeleted().Where(e => e.PersonId == created.Id).ToListAsync(TestContext.Current.CancellationToken))).Should().ContainSingle().Which.Address.Should().Be("first@x.test");
    }

    private async Task<PersonModel> Create(string displayName)
    {
        var result = await Run(x => x.Send(new CreatePersonRequest { Model = new CreatePerson { DisplayName = displayName }, ReturnRepresentation = true }, TestContext.Current.CancellationToken));
        result.IsSuccess.Should().BeTrue();
        return result.Value.Model!;
    }

    private Task<Result<PersonModel>> Update(PersonModel person, UpdateContactDetails model)
        => Run(x => x.Send(new UpdateContactDetailsRequest { CurrentUser = _administrator, PersonId = person.Id, Model = model, Version = person.Version }, TestContext.Current.CancellationToken));

    private async Task<T> Query<T>(Func<IApplicationDbContext, Task<T>> query)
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
