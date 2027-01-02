using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.People;
using Desic.Application.People.UpdateContactDetails;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;
using Desic.Domain.Roles;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Desic.Shared.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.People.UpdateContactDetails;

// the namespace has the name of the type
using UpdateContactDetails = Desic.Application.People.UpdateContactDetails.UpdateContactDetails;

public class UpdateContactDetailsRequestHandlerTests
{
    private readonly Mock<IApplicationDbContext> _dbContext = new();
    private readonly Person _person = new() { Id = 1.ToGuid(), Version = 10.ToGuid() };
    private readonly User _user = new() { Id = 2.ToGuid(), PersonId = 1.ToGuid(), Username = "someone" };
    private readonly List<UserRole> _userRoles = [];
    private readonly List<EmailAddress> _emailAddresses = [];
    private readonly List<PhoneNumber> _phoneNumbers = [];
    private readonly List<EmailAddress> _addedEmailAddresses = [];
    private readonly List<PhoneNumber> _addedPhoneNumbers = [];

    public UpdateContactDetailsRequestHandlerTests()
    {
        _dbContext.Setup(x => x.People).ReturnsDbSet([_person]);
        _dbContext.Setup(x => x.Users).ReturnsDbSet([_user]);
        _dbContext.Setup(x => x.UserRoles).ReturnsDbSet(_userRoles);
        _dbContext.Setup(x => x.EmailAddresses).ReturnsDbSet(_emailAddresses);
        _dbContext.Setup(x => x.PhoneNumbers).ReturnsDbSet(_phoneNumbers);
        _dbContext.Setup(x => x.EmailAddresses.Add(It.IsAny<EmailAddress>())).Callback<EmailAddress>(_addedEmailAddresses.Add);
        _dbContext.Setup(x => x.PhoneNumbers.Add(It.IsAny<PhoneNumber>())).Callback<PhoneNumber>(_addedPhoneNumbers.Add);
        _dbContext.SetupSequence(x => x.CreateSequentialGuid()).Returns(21.ToGuid()).Returns(22.ToGuid()).Returns(23.ToGuid()).Returns(24.ToGuid());
    }

    [Fact]
    public async Task Handle_UserRowsReplacedAndPrimaryChanged_RowsRemovedAndAddedAndVersionChangedAndSaved()
    {
        // arrange
        var kept = Email("kept@x.test", isPrimary: true, id: 11);
        var removed = Email("removed@x.test", id: 12);
        var phoneKept = Phone("+15550100001", isPrimary: true, id: 13);
        var phoneRemoved = Phone("+15550100002", id: 14);
        var version = _person.Version;

        // act: the primary moves from the kept row to a new one; a number is replaced
        var result = await Handle(new UpdateContactDetails
        {
            EmailAddresses = [new UpdateEmailAddress { Address = "kept@x.test" }, new UpdateEmailAddress { Address = "new@x.test", IsPrimary = true }],
            PhoneNumbers = [new UpdatePhoneNumber { Number = "+15550100001", IsPrimary = true }, new UpdatePhoneNumber { Number = "+15550100003" }],
        });

        // assert
        result.IsSuccess.Should().BeTrue();
        kept.IsPrimary.Should().BeFalse();
        _dbContext.Verify(x => x.EmailAddresses.Remove(removed), Times.Once());
        _dbContext.Verify(x => x.EmailAddresses.Remove(kept), Times.Never());
        _dbContext.Verify(x => x.PhoneNumbers.Remove(phoneRemoved), Times.Once());
        _dbContext.Verify(x => x.PhoneNumbers.Remove(phoneKept), Times.Never());
        var email = _addedEmailAddresses.Should().ContainSingle().Which;
        (email.Id, email.PersonId, email.Address, email.IsPrimary, email.IsVerified, email.Source).Should().Be((21.ToGuid(), _person.Id, "new@x.test", true, false, ValueSource.User));
        var phone = _addedPhoneNumbers.Should().ContainSingle().Which;
        (phone.Id, phone.PersonId, phone.Number, phone.IsPrimary, phone.IsVerified, phone.Source).Should().Be((22.ToGuid(), _person.Id, "+15550100003", false, false, ValueSource.User));
        _person.Version.Should().NotBe(version);
        VerifySaved(Times.Once());
        result.Value.Version.Should().Be(_person.Version);
        result.Value.EmailAddresses!.Select(x => x.Address).Should().Equal("new@x.test", "kept@x.test"); // primary first; the removed one is not returned
        result.Value.PhoneNumbers!.Select(x => x.Number).Should().Equal("+15550100001", "+15550100003");
    }

    [Fact]
    public async Task Handle_UserRowSentInOtherCase_RowRemovedAndNewRowWithNewIdAndTextAdded()
    {
        // arrange
        var existing = Email("a@x.test", isPrimary: true, id: 11);

        // act
        var result = await Handle(Emails(("A@x.test", true)));

        // assert
        result.IsSuccess.Should().BeTrue();
        _dbContext.Verify(x => x.EmailAddresses.Remove(existing), Times.Once());
        var added = _addedEmailAddresses.Should().ContainSingle().Which;
        added.Id.Should().Be(21.ToGuid());
        added.Id.Should().NotBe(existing.Id);
        added.Address.Should().Be("A@x.test");
        result.Value.EmailAddresses.Should().ContainSingle().Which.Address.Should().Be("A@x.test");
    }

    [Fact]
    public async Task Handle_ProviderRowSentInOtherCase_RowKeptWithTextAndVerifiedFlagAndPrimaryChanged()
    {
        // arrange
        var provider = Email("a@x.test", isPrimary: true, id: 11, source: ValueSource.IdentityProvider, isVerified: true);
        var other = Email("b@x.test", id: 12);

        // act
        var result = await Handle(Emails(("A@X.TEST", false), ("b@x.test", true)));

        // assert
        result.IsSuccess.Should().BeTrue();
        _dbContext.Verify(x => x.EmailAddresses.Remove(It.IsAny<EmailAddress>()), Times.Never());
        _addedEmailAddresses.Should().BeEmpty();
        (provider.Id, provider.Address, provider.IsVerified, provider.Source, provider.IsPrimary).Should().Be((11.ToGuid(), "a@x.test", true, ValueSource.IdentityProvider, false));
        other.IsPrimary.Should().BeTrue();
        VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Handle_PrimaryPhoneMovedFromProviderRowToUserRow_BothRowsKeptAndSaved()
    {
        // arrange
        var provider = Phone("+15550100001", isPrimary: true, id: 11, source: ValueSource.IdentityProvider);
        var own = Phone("+15550100002", id: 12);

        // act
        var result = await Handle(new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [new UpdatePhoneNumber { Number = "+15550100001" }, new UpdatePhoneNumber { Number = "+15550100002", IsPrimary = true }] });

        // assert
        result.IsSuccess.Should().BeTrue();
        (provider.IsPrimary, own.IsPrimary).Should().Be((false, true));
        _dbContext.Verify(x => x.PhoneNumbers.Remove(It.IsAny<PhoneNumber>()), Times.Never());
        _addedPhoneNumbers.Should().BeEmpty();
        VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Handle_ProviderRowNotSent_ValidationErrorKeyedByListAndNothingChanged()
    {
        // arrange
        Email("a@x.test", isPrimary: true, id: 11, source: ValueSource.IdentityProvider);
        Phone("+15550100001", isPrimary: true, id: 12, source: ValueSource.IdentityProvider);
        var version = _person.Version;

        // act
        var result = await Handle(new UpdateContactDetails { EmailAddresses = [new UpdateEmailAddress { Address = "other@x.test", IsPrimary = true }], PhoneNumbers = [] });

        // assert
        var error = result.Error.Should().BeOfType<ValidationError>().Subject;
        error.Failures.Keys.Order().Should().Equal(nameof(UpdateContactDetails.EmailAddresses), nameof(UpdateContactDetails.PhoneNumbers));
        error.Failures[nameof(UpdateContactDetails.PhoneNumbers)].Should().ContainSingle().Which.Should().Contain("identity provider");
        _addedEmailAddresses.Should().BeEmpty();
        _dbContext.Verify(x => x.EmailAddresses.Remove(It.IsAny<EmailAddress>()), Times.Never());
        _person.Version.Should().Be(version);
        VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Handle_PhoneOfProviderInOtherForm_ValidationError()
    {
        Phone("+15550100001", isPrimary: true, id: 12, source: ValueSource.IdentityProvider);

        // numbers are compared exactly
        (await Handle(new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [new UpdatePhoneNumber { Number = "+1555010000", IsPrimary = true }] })).Error.Should().BeOfType<ValidationError>();
    }

    [Fact]
    public async Task Handle_EmptyLists_AllUserRowsRemoved()
    {
        // arrange
        var email = Email("a@x.test", isPrimary: true, id: 11);
        var phone = Phone("+15550100001", isPrimary: true, id: 12);

        // act
        var result = await Handle(new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [] });

        // assert
        result.IsSuccess.Should().BeTrue();
        _dbContext.Verify(x => x.EmailAddresses.Remove(email), Times.Once());
        _dbContext.Verify(x => x.PhoneNumbers.Remove(phone), Times.Once());
        result.Value.EmailAddresses.Should().BeEmpty();
        result.Value.PhoneNumbers.Should().BeEmpty();
        VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Handle_SameValuesAgain_NothingChangedAndVersionKept()
    {
        // arrange
        Email("a@x.test", isPrimary: true, id: 11);
        Email("b@x.test", id: 12, source: ValueSource.IdentityProvider);
        Phone("+15550100001", isPrimary: true, id: 13);
        var version = _person.Version;
        var details = new UpdateContactDetails { EmailAddresses = [new UpdateEmailAddress { Address = "a@x.test", IsPrimary = true }, new UpdateEmailAddress { Address = "B@x.test" }], PhoneNumbers = [new UpdatePhoneNumber { Number = "+15550100001", IsPrimary = true }] };

        // act
        var result = await Handle(details);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Version.Should().Be(version);
        _person.Version.Should().Be(version);
        _addedEmailAddresses.Should().BeEmpty();
        _dbContext.Verify(x => x.EmailAddresses.Remove(It.IsAny<EmailAddress>()), Times.Never());
        VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Handle_PersonDoesNotExist_NotFoundError()
    {
        (await Handle(Emails(), personId: 9.ToGuid())).Error.Should().BeOfType<NotFoundError>();
        VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Handle_OtherVersion_VersionMismatchErrorAndNotChanged()
    {
        var email = Email("a@x.test", isPrimary: true, id: 11);

        (await Handle(Emails(("b@x.test", true)), version: 11.ToGuid())).Error.Should().BeOfType<VersionMismatchError>();

        _dbContext.Verify(x => x.EmailAddresses.Remove(email), Times.Never());
        VerifySaved(Times.Never());
    }

    [Theory]
    [InlineData(Permissions.People.Update)]
    [InlineData(Permissions.People.ReadContactDetails)]
    public async Task Handle_OtherPersonWithOnlyOneOfThePermissions_PermissionRequiredError(string permission)
    {
        var result = await Handle(Emails(), permissions: [permission]);

        result.Error.Should().BeOfType<PermissionRequiredError>().Which.Message.Should().Contain(permission == Permissions.People.Update ? Permissions.People.ReadContactDetails : Permissions.People.Update);
        VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Handle_OwnPersonWithoutPermissions_Success() // the endpoint requires both, the use case doesn't for the caller's own person
        => (await Handle(Emails(("a@x.test", true)), permissions: [], ownPersonId: _person.Id)).IsSuccess.Should().BeTrue();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_PersonOfAdministrator_OnlyAllowedForAdministrators(bool byAdministrator)
    {
        // arrange
        _userRoles.Add(new UserRole { RoleId = SystemRoles.Administrator.Id, UserId = _user.Id });

        // act: the caller has both permissions, which is not enough
        var result = await Handle(Emails(("a@x.test", true)), byAdministrator: byAdministrator);

        // assert
        result.IsSuccess.Should().Be(byAdministrator);
        if (!byAdministrator) result.Error.Should().BeOfType<PermissionRequiredError>();
        VerifySaved(byAdministrator ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task Handle_ChangedByConcurrentRequestBeforeSaving_VersionMismatchError()
    {
        _dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new DbUpdateConcurrencyException());

        (await Handle(Emails(("a@x.test", true)))).Error.Should().BeOfType<VersionMismatchError>();
    }

    [Fact]
    public void ToString_Request_ContainsNeitherAddressNorNumber()
    {
        var request = new UpdateContactDetailsRequest
        {
            CurrentUser = new CurrentUser(Id: 4.ToGuid(), Username: "current", Permissions: new HashSet<string>()),
            PersonId = _person.Id,
            Model = new UpdateContactDetails { EmailAddresses = [new UpdateEmailAddress { Address = "secret@example.com", IsPrimary = true }], PhoneNumbers = [new UpdatePhoneNumber { Number = "+15550199999", IsPrimary = true }] },
            Version = _person.Version,
        };

        var text = request.ToString();

        text.Should().Contain("EmailAddresses = 1").And.Contain("PhoneNumbers = 1").And.NotContainAny("secret", "example.com", "5550199999");
        request.Model.EmailAddresses[0].ToString().Should().NotContain("secret");
        request.Model.PhoneNumbers[0].ToString().Should().NotContain("5550199999");
    }

    private EmailAddress Email(string address, bool isPrimary = false, int id = 0, ValueSource source = ValueSource.User, bool isVerified = false)
    {
        var row = new EmailAddress { Id = id.ToGuid(), PersonId = _person.Id, Address = address, IsPrimary = isPrimary, Source = source, IsVerified = isVerified };
        _emailAddresses.Add(row);
        return row;
    }

    private PhoneNumber Phone(string number, bool isPrimary = false, int id = 0, ValueSource source = ValueSource.User)
    {
        var row = new PhoneNumber { Id = id.ToGuid(), PersonId = _person.Id, Number = number, IsPrimary = isPrimary, Source = source };
        _phoneNumbers.Add(row);
        return row;
    }

    private static UpdateContactDetails Emails(params (string Address, bool IsPrimary)[] addresses)
        => new() { EmailAddresses = [.. addresses.Select(x => new UpdateEmailAddress { Address = x.Address, IsPrimary = x.IsPrimary })], PhoneNumbers = [] };

    private Task<Result<PersonModel>> Handle(UpdateContactDetails model, Guid? personId = null, Guid? version = null, string[]? permissions = null, Guid? ownPersonId = null, bool byAdministrator = false)
    {
        var request = new UpdateContactDetailsRequest
        {
            CurrentUser = new CurrentUser(Id: 4.ToGuid(), Username: "current", Permissions: (permissions ?? [Permissions.People.Update, Permissions.People.ReadContactDetails]).ToHashSet()) { IsAdministrator = byAdministrator, PersonId = ownPersonId ?? 5.ToGuid() },
            PersonId = personId ?? _person.Id,
            Model = model,
            Version = version ?? _person.Version,
        };
        return new UpdateContactDetailsRequestHandler(logger: NullLogger<UpdateContactDetailsRequestHandler>.Instance, dbContext: _dbContext.Object).Handle(request, TestContext.Current.CancellationToken);
    }

    private void VerifySaved(Times times) => _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), times);
}
