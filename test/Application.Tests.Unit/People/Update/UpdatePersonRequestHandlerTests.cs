using AwesomeAssertions;
using Desic.Application.Authorization;
using Desic.Application.CldrLocales;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.People;
using Desic.Application.People.Update;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.EmailAddresses;
using Desic.Domain.IanaTimeZones;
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

namespace Desic.Application.Tests.Unit.People.Update;

public class UpdatePersonRequestHandlerTests
{
    private readonly Mock<IApplicationDbContext> _dbContext = new();
    private readonly Mock<ICldrLocales> _locales = new();
    private readonly Person _person = new()
    {
        Id = 1.ToGuid(),
        Version = 10.ToGuid(),
        DisplayName = "Old Name",
        GivenName = "Old",
        FamilyName = "Name",
        Locale = "en-US",
        TimeZone = "UTC",
    };
    private readonly User _user = new() { Id = 2.ToGuid(), PersonId = 1.ToGuid(), Username = "someone" };
    private readonly List<UserRole> _userRoles = [];
    private static readonly UpdatePerson _newValues = new() { DisplayName = "New Name", GivenName = "New", FamilyName = "Name", Locale = "nl-NL", TimeZone = "Europe/Amsterdam" };

    public UpdatePersonRequestHandlerTests()
    {
        _dbContext.Setup(x => x.IanaTimeZones).ReturnsDbSet([new IanaTimeZone { Name = "Europe/Amsterdam" }, new IanaTimeZone { Name = "UTC" }, new IanaTimeZone { Name = "Europe/Removed", DeletedOn = DateTime.UtcNow }]);
        _locales.Setup(x => x.Contains(It.IsIn("en-US", "nl-NL"))).Returns(true);
        _dbContext.Setup(x => x.People).ReturnsDbSet([_person]);
        _dbContext.Setup(x => x.Users).ReturnsDbSet([_user]);
        _dbContext.Setup(x => x.UserRoles).ReturnsDbSet(_userRoles);
        _dbContext.Setup(x => x.EmailAddresses).ReturnsDbSet([new EmailAddress { PersonId = _person.Id, Address = "a@example.com" }]);
        _dbContext.Setup(x => x.PhoneNumbers).ReturnsDbSet([new PhoneNumber { PersonId = _person.Id, Number = "+15550100001" }]);
    }

    [Fact]
    public async Task Handle_ValidRequest_ValuesReplacedAndPersonReturnedWithUserIdAndContactDetails()
    {
        // act
        var result = await Handle(permissions: [Permissions.People.Update, Permissions.People.ReadContactDetails]);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.DisplayName.Should().Be("New Name");
        result.Value.UserId.Should().Be(_user.Id);
        result.Value.EmailAddresses.Should().ContainSingle();
        result.Value.PhoneNumbers.Should().ContainSingle();
        _person.Locale.Should().Be("nl-NL");
        _person.TimeZone.Should().Be("Europe/Amsterdam");
        VerifySaved(Times.Once());
    }

    [Fact]
    public async Task Handle_MissingValues_ValuesCleared()
    {
        (await Handle(model: new UpdatePerson { DisplayName = "New Name" })).IsSuccess.Should().BeTrue();

        _person.DisplayName.Should().Be("New Name");
        new[] { _person.GivenName, _person.FamilyName, _person.Locale, _person.TimeZone }.Should().AllBeEquivalentTo((string?)null);
    }

    [Fact]
    public async Task Handle_CallerWithoutContactDetailsPermission_ModelWithoutContactDetails()
    {
        var result = await Handle(permissions: [Permissions.People.Update]);

        result.IsSuccess.Should().BeTrue();
        result.Value.EmailAddresses.Should().BeNull();
        result.Value.PhoneNumbers.Should().BeNull();
    }

    [Fact]
    public async Task Handle_PersonDoesNotExist_NotFoundError()
    {
        (await Handle(id: 9.ToGuid())).Error.Should().BeOfType<NotFoundError>();
        VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Handle_OtherVersion_VersionMismatchErrorAndNotChanged()
    {
        (await Handle(version: 11.ToGuid())).Error.Should().BeOfType<VersionMismatchError>();

        _person.DisplayName.Should().Be("Old Name");
        VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Handle_OtherPersonWithoutPermission_PermissionRequiredError()
    {
        (await Handle(permissions: [])).Error.Should().BeOfType<PermissionRequiredError>();

        _person.DisplayName.Should().Be("Old Name");
        VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Handle_OwnPersonWithoutPermission_Success() // the endpoint requires people.update, the use case doesn't for the caller's own person
    {
        (await Handle(permissions: [], ownPersonId: _person.Id)).IsSuccess.Should().BeTrue();

        _person.DisplayName.Should().Be("New Name");
    }

    [Fact]
    public async Task Handle_OwnPersonWithoutContactDetailsPermission_ModelWithContactDetails()
    {
        var result = await Handle(permissions: [], ownPersonId: _person.Id);

        result.Value.EmailAddresses.Should().ContainSingle();
        result.Value.PhoneNumbers.Should().ContainSingle();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_PersonOfAdministrator_OnlyAllowedForAdministrators(bool byAdministrator)
    {
        // arrange
        _userRoles.Add(new UserRole { RoleId = SystemRoles.Administrator.Id, UserId = _user.Id });

        // act: the caller has people.update, which is not enough
        var result = await Handle(permissions: [Permissions.People.Update], byAdministrator: byAdministrator);

        // assert
        result.IsSuccess.Should().Be(byAdministrator);
        if (!byAdministrator) result.Error.Should().BeOfType<PermissionRequiredError>();
        VerifySaved(byAdministrator ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task Handle_ProviderValueChanged_ValidationErrorKeyedByPropertyAndNothingChanged()
    {
        // arrange
        _person.DisplayNameSource = ValueSource.IdentityProvider;
        _person.LocaleSource = ValueSource.IdentityProvider;

        // act
        var result = await Handle(); // the new values differ from the current ones

        // assert
        var error = result.Error.Should().BeOfType<ValidationError>().Subject;
        error.Failures.Keys.Order().Should().Equal(nameof(UpdatePerson.DisplayName), nameof(UpdatePerson.Locale));
        _person.DisplayName.Should().Be("Old Name");
        _person.GivenName.Should().Be("Old"); // none of the values is changed
        VerifySaved(Times.Never());
    }

    [Fact]
    public async Task Handle_ProviderValueSentUnchanged_OtherValuesChangedAndSourceKept()
    {
        // arrange
        _person.DisplayNameSource = ValueSource.IdentityProvider;

        // act
        var result = await Handle(model: _newValues with { DisplayName = "Old Name" });

        // assert
        result.IsSuccess.Should().BeTrue();
        _person.DisplayName.Should().Be("Old Name");
        _person.DisplayNameSource.Should().Be(ValueSource.IdentityProvider);
        _person.GivenName.Should().Be("New");
        _person.GivenNameSource.Should().Be(ValueSource.User);
    }

    [Fact]
    public async Task Handle_ProviderValueCleared_ValidationError()
    {
        _person.GivenNameSource = ValueSource.IdentityProvider;

        (await Handle(model: _newValues with { GivenName = null })).Error.Should().BeOfType<ValidationError>().Which.Failures.Keys.Should().Equal(nameof(UpdatePerson.GivenName));
    }

    [Theory]
    [InlineData("en-US", "UTC", "nl-NL", "Europe/Amsterdam")]
    [InlineData("en-US", "UTC", null, null)]
    [InlineData("de", "Asia/Calcutta", "de", "Asia/Calcutta")] // unknown values that don't change
    [InlineData("de", "Asia/Calcutta", "nl-NL", "Europe/Amsterdam")]
    [InlineData("en-US", "UTC", "xx-XX", "UTC", nameof(UpdatePerson.Locale))]
    [InlineData("en-US", "UTC", "nl-nl", "UTC", nameof(UpdatePerson.Locale))] // other capitals
    [InlineData("en-US", "UTC", "en-US", "Europe/Nowhere", nameof(UpdatePerson.TimeZone))]
    [InlineData("en-US", "UTC", "en-US", "utc", nameof(UpdatePerson.TimeZone))]
    [InlineData("en-US", "UTC", "en-US", "Europe/Removed", nameof(UpdatePerson.TimeZone))] // deleted
    [InlineData("de", "Asia/Calcutta", "fr", "Asia/Saigon", nameof(UpdatePerson.Locale), nameof(UpdatePerson.TimeZone))] // both errors at once
    public async Task Handle_LocaleAndTimeZone_OnlyKnownOrUnchangedValuesSaved(string currentLocale, string currentTimeZone, string? locale, string? timeZone, params string[] expectedKeys)
    {
        // arrange
        (_person.Locale, _person.TimeZone) = (currentLocale, currentTimeZone);

        // act
        var result = await Handle(model: _newValues with { Locale = locale, TimeZone = timeZone });

        // assert
        result.IsSuccess.Should().Be(expectedKeys.Length == 0);
        if (expectedKeys.Length > 0) result.Error.Should().BeOfType<ValidationError>().Which.Failures.Keys.Should().Equal(expectedKeys);
        _person.Locale.Should().Be(expectedKeys.Length == 0 ? locale : currentLocale);
        _person.TimeZone.Should().Be(expectedKeys.Length == 0 ? timeZone : currentTimeZone);
    }

    [Fact]
    public async Task Handle_ProviderValuesChangedToUnknownOnes_OnlyTheErrorOfTheProvider()
    {
        // arrange
        _person.LocaleSource = ValueSource.IdentityProvider;
        _person.TimeZoneSource = ValueSource.IdentityProvider;

        // act
        var result = await Handle(model: _newValues with { Locale = "xx-XX", TimeZone = "Europe/Nowhere" });

        // assert
        result.Error.Should().BeOfType<ValidationError>().Which.Failures.Values.Should().HaveCount(2).And.AllSatisfy(x => x.Should().ContainSingle().Which.Should().Contain("identity provider"));
    }

    [Fact]
    public async Task Handle_ChangedByConcurrentRequestBeforeSaving_VersionMismatchError()
    {
        _dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new DbUpdateConcurrencyException());

        (await Handle()).Error.Should().BeOfType<VersionMismatchError>();
    }

    private Task<Result<PersonModel>> Handle(Guid? id = null, UpdatePerson? model = null, Guid? version = null, string[]? permissions = null, Guid? ownPersonId = null, bool byAdministrator = false)
    {
        var request = new UpdatePersonRequest
        {
            CurrentUser = new CurrentUser(Id: 4.ToGuid(), Username: "current", Permissions: (permissions ?? [Permissions.People.Update]).ToHashSet()) { IsAdministrator = byAdministrator, PersonId = ownPersonId ?? 5.ToGuid() },
            Id = id ?? _person.Id,
            Model = model ?? _newValues,
            Version = version ?? _person.Version,
        };
        return new UpdatePersonRequestHandler(logger: NullLogger<UpdatePersonRequestHandler>.Instance, dbContext: _dbContext.Object, locales: _locales.Object).Handle(request, TestContext.Current.CancellationToken);
    }

    private void VerifySaved(Times times) => _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), times);
}
