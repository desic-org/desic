using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Common.Models;
using Desic.Application.People;
using Desic.Application.People.Get;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Infrastructure.Data.TestData.People;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.People.Get;

public class GetPersonByIdRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly CurrentUser _reader = new(Id: Guid.CreateVersion7(), Username: "reader", Permissions: new HashSet<string> { Permissions.People.Read });
    private static readonly CurrentUser _contactReader = new(Id: Guid.CreateVersion7(), Username: "contact-reader", Permissions: new HashSet<string> { Permissions.People.Read, Permissions.People.ReadContactDetails });

    [Fact]
    public async Task Send_PersonWithUserAndContactDetails_SuccessWithEverything()
    {
        // arrange
        var user = TestUsers.User01Active; // exists in seeded data, with an email address and a phone number

        // act
        var result = await Send(_contactReader, user.PersonId);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(new { Id = user.PersonId, DisplayName = "Predefined User 1", GivenName = "Predefined", FamilyName = "User 1", UserId = (Guid?)user.Id }, x => x.ExcludingMissingMembers());
        result.Value.Version.Should().NotBeEmpty();
        result.Value.EmailAddresses.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Id = TestPeople.GetEmailAddressId(1), Address = "predefined-1@desic.test", IsPrimary = true, IsVerified = false, Source = ValueSource.User });
        result.Value.PhoneNumbers.Should().ContainSingle().Which.Number.Should().Be("+15550100001");
    }

    [Fact]
    public async Task Send_ContactWithoutUser_SuccessWithoutUserId()
    {
        var result = await Send(_contactReader, TestPeople.GetId(TestPeople.FirstContactSequentialId));

        result.Value.UserId.Should().BeNull();
        result.Value.EmailAddresses.Should().ContainSingle().Which.Address.Should().Be("contact-1000000001@desic.test");
        result.Value.PhoneNumbers.Should().BeEmpty();
    }

    [Fact]
    public async Task Send_WithoutContactDetailsPermission_NoContactDetails()
    {
        var result = await Send(_reader, TestUsers.User01Active.PersonId);

        result.IsSuccess.Should().BeTrue();
        result.Value.DisplayName.Should().Be("Predefined User 1");
        result.Value.EmailAddresses.Should().BeNull();
        result.Value.PhoneNumbers.Should().BeNull();
    }

    [Fact]
    public async Task Send_OwnPersonWithoutPermissions_SuccessWithContactDetails()
    {
        var own = new CurrentUser(Id: TestUsers.User04Active.Id, Username: "own", Permissions: new HashSet<string>()) { PersonId = TestUsers.User04Active.PersonId };

        var result = await Send(own, own.PersonId);

        result.Value.EmailAddresses.Should().ContainSingle().Which.Address.Should().Be("predefined-4@desic.test");
        result.Value.PhoneNumbers.Should().ContainSingle();
    }

    [Fact]
    public async Task Send_OtherPersonWithoutPermissions_PermissionRequiredError()
        => (await Send(new CurrentUser(Id: Guid.CreateVersion7(), Username: "nobody", Permissions: new HashSet<string>()), TestUsers.User01Active.PersonId)).Error.Should().BeOfType<PermissionRequiredError>();

    [Fact]
    public async Task Send_PersonDoesNotExist_NotFoundError()
        => (await Send(_contactReader, new Guid("A0000000-0000-0000-0000-000000000001"))).Error.Should().BeOfType<NotFoundError>(); // does not exist in seeded data

    [Fact]
    public async Task Send_PersonSoftDeleted_NotFoundError()
        => (await Send(_contactReader, TestUsers.User03DeletedInactive.PersonId)).Error.Should().BeOfType<NotFoundError>(); // exists (soft deleted, with an email address) in seeded data

    [Theory]
    [InlineData(DeletedItems.Include)]
    [InlineData(DeletedItems.Only)]
    public async Task Send_PersonSoftDeletedAndRequested_SuccessWithContactDetails(DeletedItems deleted)
    {
        var caller = _contactReader with { Permissions = new HashSet<string> { Permissions.People.Read, Permissions.People.ReadContactDetails, Permissions.People.ReadDeleted } };

        var result = await Send(caller, TestUsers.User03DeletedInactive.PersonId, deleted);

        result.Value.Deleted.Should().NotBeNull();
        result.Value.EmailAddresses.Should().ContainSingle().Which.Address.Should().Be("predefined-3@desic.test");
    }

    [Fact]
    public async Task Send_DeletedEmailAddress_NotReturned()
    {
        // arrange
        var personId = TestUsers.User05Active.PersonId;
        await using (var scope = ServiceProvider.CreateAsyncScope())
        {
            // rows can only be saved together with a change to their person
            var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var person = await dbContext.People.WhereNotDeleted().AsTracking().SingleAsync(x => x.Id == personId, TestContext.Current.CancellationToken);
            person.Version = Guid.CreateVersion7();
            var deleted = new EmailAddress { Id = dbContext.CreateSequentialGuid(), PersonId = personId, Address = "deleted@desic.test" };
            dbContext.EmailAddresses.Add(deleted);
            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
            person.Version = Guid.CreateVersion7();
            dbContext.EmailAddresses.Remove(deleted); // soft deleted by the interceptor
            await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // act
        var result = await Send(_contactReader, personId);

        // assert
        result.Value.EmailAddresses.Should().ContainSingle().Which.Address.Should().Be("predefined-5@desic.test");
    }

    private async Task<Result<PersonModel>> Send(CurrentUser currentUser, Guid id, DeletedItems deleted = DeletedItems.Exclude)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new GetPersonByIdRequest { CurrentUser = currentUser, Deleted = deleted, Id = id }, TestContext.Current.CancellationToken);
    }
}
