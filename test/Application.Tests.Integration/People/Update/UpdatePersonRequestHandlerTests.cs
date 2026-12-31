using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.People;
using Desic.Application.People.Create;
using Desic.Application.People.Get;
using Desic.Application.People.Update;
using Desic.Application.People.UpdateContactDetails;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.People.Update;

// the namespace has the name of the type
using UpdateContactDetails = Desic.Application.People.UpdateContactDetails.UpdateContactDetails;

public class UpdatePersonRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly CurrentUser _administrator = new(Id: TestUsers.User01Active.Id, Username: TestUsers.User01Active.Username, Permissions: Permissions.All) { IsAdministrator = true };

    [Fact]
    public async Task Send_ValidRequest_SavedWithNewVersion()
    {
        // arrange
        var created = await Create("Update Valid");

        // act
        var result = await Update(created.Id, new UpdatePerson { DisplayName = "Update Valid New", Locale = "nl-NL" }, created.Version);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.DisplayName.Should().Be("Update Valid New");
        result.Value.Version.Should().NotBe(created.Version);
        var stored = await Run(x => x.Send(new GetPersonByIdRequest { CurrentUser = _administrator, Id = created.Id }, TestContext.Current.CancellationToken));
        stored.Value.Should().BeEquivalentTo(result.Value);
        stored.Value.GivenName.Should().BeNull(); // a missing value is cleared
    }

    [Fact]
    public async Task Send_OutdatedVersion_VersionMismatchErrorAndFirstChangeKept()
    {
        // arrange
        var created = await Create("Update Outdated");
        (await Update(created.Id, new UpdatePerson { DisplayName = "First" }, created.Version)).IsSuccess.Should().BeTrue();

        // act
        var result = await Update(created.Id, new UpdatePerson { DisplayName = "Second" }, created.Version);

        // assert
        result.Error.Should().BeOfType<VersionMismatchError>();
        (await Run(x => x.Send(new GetPersonByIdRequest { CurrentUser = _administrator, Id = created.Id }, TestContext.Current.CancellationToken))).Value.DisplayName.Should().Be("First");
    }

    [Fact]
    public async Task Send_DisplayNameNull_ValidationErrorAndPersonUnchanged()
    {
        // arrange
        var created = await Create("Update Null");

        // act
        var result = await Update(created.Id, new UpdatePerson { DisplayName = null!, GivenName = "Never" }, created.Version);

        // assert
        result.Error.Should().BeOfType<ValidationError>().Which.Failures.Should().ContainKey(nameof(UpdatePerson.DisplayName));
        var stored = await Run(x => x.Send(new GetPersonByIdRequest { CurrentUser = _administrator, Id = created.Id }, TestContext.Current.CancellationToken));
        (stored.Value.DisplayName, stored.Value.GivenName, stored.Value.Version).Should().Be(("Update Null", "Given", created.Version));
    }

    [Fact]
    public async Task Send_TimeZoneWithOtherCapitals_ValidationErrorAndPersonUnchanged()
    {
        // arrange
        var created = await Create("Update Capitals");

        // act
        var result = await Update(created.Id, new UpdatePerson { DisplayName = "Never", TimeZone = "europe/amsterdam" }, created.Version);

        // assert
        result.Error.Should().BeOfType<ValidationError>().Which.Failures.Keys.Should().Equal(nameof(UpdatePerson.TimeZone));
        var stored = await Run(x => x.Send(new GetPersonByIdRequest { CurrentUser = _administrator, Id = created.Id }, TestContext.Current.CancellationToken));
        (stored.Value.DisplayName, stored.Value.TimeZone, stored.Value.Version).Should().Be(("Update Capitals", null, created.Version));
    }

    [Fact]
    public async Task Send_PersonWithUser_ReturnedWithUserIdAndContactDetails()
    {
        var user = TestUsers.User01Active;
        var current = (await Run(x => x.Send(new GetPersonByIdRequest { CurrentUser = _administrator, Id = user.PersonId }, TestContext.Current.CancellationToken))).Value;

        var result = await Update(user.PersonId, new UpdatePerson { DisplayName = "Predefined User 1 Updated" }, current.Version);

        result.IsSuccess.Should().BeTrue();
        result.Value.UserId.Should().Be(user.Id);
        result.Value.EmailAddresses.Should().ContainSingle().Which.Address.Should().Be("predefined-1@desic.test"); // untouched by the update
    }

    [Fact]
    public async Task Send_ContactDetailsRemovedBefore_NotReturned()
    {
        // arrange
        var created = await Create("Update Removed");
        var version = created.Version;
        foreach (var details in new[]
        {
            new UpdateContactDetails { EmailAddresses = [new UpdateEmailAddress { Address = "removed@x.test", IsPrimary = true }], PhoneNumbers = [new UpdatePhoneNumber { Number = "+15550100001", IsPrimary = true }] },
            new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [] },
        })
        {
            version = (await Run(x => x.Send(new UpdateContactDetailsRequest { CurrentUser = _administrator, PersonId = created.Id, Model = details, Version = version }, TestContext.Current.CancellationToken))).Value.Version;
        }

        // act
        var result = await Update(created.Id, new UpdatePerson { DisplayName = "Update Removed New" }, version);

        // assert
        result.Value.EmailAddresses.Should().BeEmpty();
        result.Value.PhoneNumbers.Should().BeEmpty();
    }

    private async Task<CreatePersonResult> Create(string displayName)
    {
        var result = await Run(x => x.Send(new CreatePersonRequest { Model = new CreatePerson { DisplayName = displayName, GivenName = "Given" } }, TestContext.Current.CancellationToken));
        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    private Task<Result<PersonModel>> Update(Guid id, UpdatePerson model, Guid version)
        => Run(x => x.Send(new UpdatePersonRequest { CurrentUser = _administrator, Id = id, Model = model, Version = version }, TestContext.Current.CancellationToken));

    // each request gets its own scope, as in the Api
    private async Task<T> Run<T>(Func<IMediator, Task<T>> send)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await send(scope.ServiceProvider.GetRequiredService<IMediator>());
    }
}
