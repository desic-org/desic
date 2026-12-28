using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.People.IdentityProvider;
using Desic.Application.Users;
using Desic.Application.Users.Register;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;
using Desic.Domain.UserIdentities;
using Desic.Domain.Users;
using Desic.Shared.Extensions;
using EntityFramework.Exceptions.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.Users.Register;

public class RegisterUserRequestHandlerTests
{
    private const string Username = "username";
    private static readonly ExternalIdentity _identity = new(Issuer: "https://issuer.test/", Subject: "subject");
    private readonly Mock<IApplicationDbContext> _dbContext = new();
    private readonly FakeLogger<RegisterUserRequestHandler> _logger = new();
    private readonly List<User> _users = [];
    private readonly List<Person> _people = [];
    private readonly List<UserIdentity> _userIdentities = [];
    private readonly List<EmailAddress> _emailAddresses = [];
    private readonly List<PhoneNumber> _phoneNumbers = [];

    public RegisterUserRequestHandlerTests()
    {
        _dbContext.Setup(x => x.Users).ReturnsDbSet(_users);
        _dbContext.Setup(x => x.People).ReturnsDbSet(_people);
        _dbContext.Setup(x => x.UserIdentities).ReturnsDbSet(_userIdentities);
        _dbContext.Setup(x => x.EmailAddresses).ReturnsDbSet(_emailAddresses);
        _dbContext.Setup(x => x.PhoneNumbers).ReturnsDbSet(_phoneNumbers);
        _dbContext.SetupSequence(x => x.CreateSequentialGuid()).Returns(1.ToGuid()).Returns(2.ToGuid()).Returns(3.ToGuid()).Returns(4.ToGuid()).Returns(5.ToGuid()); // user, person, identity, email address, phone number
    }

    [Fact]
    public async Task Handle_ProfileWithDroppedValues_NamesLoggedWithoutTheValues()
    {
        // act
        var result = await Handle(IdentityProviderProfile.Create("Ann Smith", null, null, null, null, "not-an-address-secret", false, null, false, null));

        // assert
        result.IsSuccess.Should().BeTrue();
        _logger.Collector.GetSnapshot().Where(x => x.Level == LogLevel.Debug && x.Message.Contains("dropped", StringComparison.Ordinal)).Should().ContainSingle().Which.Message.Should().Contain("EmailAddress");
        _logger.Collector.GetSnapshot().Should().OnlyContain(x => !x.Message.Contains("not-an-address-secret", StringComparison.Ordinal) && !x.Message.Contains("Ann Smith", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Handle_ValidRequest_LinkedUserCreatedByItself()
    {
        // arrange
        User? user = null;
        Person? person = null;
        UserIdentity? userIdentity = null;
        _dbContext.Setup(x => x.Users.Add(It.IsAny<User>())).Callback<User>(x => user = x);
        _dbContext.Setup(x => x.People.Add(It.IsAny<Person>())).Callback<Person>(x => person = x);
        _dbContext.Setup(x => x.UserIdentities.Add(It.IsAny<UserIdentity>())).Callback<UserIdentity>(x => userIdentity = x);

        // act
        var result = await Handle();

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(1.ToGuid());
        result.Value.Username.Should().Be(Username);
        result.Value.PersonId.Should().Be(2.ToGuid());
        result.Value.DisplayName.Should().BeNull(); // the new person is empty
        user.Should().NotBeNull();
        user.IsActive.Should().BeTrue();
        user.CreatedById.Should().Be(user.Id);
        user.CreatedByName.Should().Be(Username);
        user.CreatedByTypeId.Should().Be(User.ClassEntityType.Id);
        user.ModifiedById.Should().Be(user.Id);
        person.Should().NotBeNull();
        person.Id.Should().Be(2.ToGuid()).And.Be(user.PersonId);
        person.CreatedById.Should().Be(user.Id);
        person.ModifiedById.Should().Be(user.Id);
        person.CreatedOn.Should().Be(user.CreatedOn).And.NotBe(default);
        userIdentity.Should().NotBeNull();
        userIdentity.UserId.Should().Be(user.Id);
        userIdentity.Issuer.Should().Be(_identity.Issuer);
        userIdentity.Subject.Should().Be(_identity.Subject);
        userIdentity.ProfileHash.Should().Be(IdentityProviderProfile.Empty.Hash); // registering without claims still records the empty profile as applied
        userIdentity.ProfileTokenIssuedOn.Should().BeNull();
        userIdentity.CreatedById.Should().Be(user.Id);
        userIdentity.CreatedOn.Should().Be(user.CreatedOn).And.NotBe(default);
        _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once());
        _dbContext.Verify(x => x.EmailAddresses.Add(It.IsAny<EmailAddress>()), Times.Never()); // nothing in the profile
        _dbContext.Verify(x => x.PhoneNumbers.Add(It.IsAny<PhoneNumber>()), Times.Never());
    }

    [Fact]
    public async Task Handle_ProfileWithValues_PersonAndRowsFilledFromIdentityProviderAndCreatedByTheUser()
    {
        // arrange
        User? user = null;
        Person? person = null;
        _dbContext.Setup(x => x.Users.Add(It.IsAny<User>())).Callback<User>(x => user = x);
        UserIdentity? userIdentity = null;
        _dbContext.Setup(x => x.UserIdentities.Add(It.IsAny<UserIdentity>())).Callback<UserIdentity>(x => userIdentity = x);
        _dbContext.Setup(x => x.People.Add(It.IsAny<Person>())).Callback<Person>(x => person = x);
        List<EmailAddress> addedEmailAddresses = [];
        List<PhoneNumber> addedPhoneNumbers = [];
        _dbContext.Setup(x => x.EmailAddresses.Add(It.IsAny<EmailAddress>())).Callback<EmailAddress>(addedEmailAddresses.Add);
        _dbContext.Setup(x => x.PhoneNumbers.Add(It.IsAny<PhoneNumber>())).Callback<PhoneNumber>(addedPhoneNumbers.Add);
        var profile = IdentityProviderProfile.Create("Ann Smith", "Ann", "Smith", "en-GB", "Europe/London", "ann@example.com", true, "+15550100", false, new DateTime(2026, 5, 6, 7, 8, 9, DateTimeKind.Utc));

        // act
        var result = await Handle(profile);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.DisplayName.Should().Be("Ann Smith");
        user.Should().NotBeNull();
        person.Should().NotBeNull();
        userIdentity.Should().NotBeNull();
        userIdentity.ProfileHash.Should().Be(profile.Hash).And.NotBe(IdentityProviderProfile.Empty.Hash);
        userIdentity.ProfileTokenIssuedOn.Should().Be(new DateTime(2026, 5, 6, 7, 8, 9, DateTimeKind.Utc));
        person.DisplayName.Should().Be("Ann Smith");
        person.DisplayNameSource.Should().Be(ValueSource.IdentityProvider);
        person.GivenName.Should().Be("Ann");
        person.FamilyName.Should().Be("Smith");
        person.Locale.Should().Be("en-GB");
        person.TimeZone.Should().Be("Europe/London");
        person.TimeZoneSource.Should().Be(ValueSource.IdentityProvider);
        var email = addedEmailAddresses.Should().ContainSingle().Which;
        email.Id.Should().Be(4.ToGuid());
        email.PersonId.Should().Be(person.Id);
        email.Address.Should().Be("ann@example.com");
        email.IsVerified.Should().BeTrue();
        email.IsPrimary.Should().BeTrue();
        email.Source.Should().Be(ValueSource.IdentityProvider);
        email.CreatedById.Should().Be(user.Id);
        email.ModifiedById.Should().Be(user.Id);
        email.CreatedOn.Should().Be(user.CreatedOn).And.NotBe(default);
        var phone = addedPhoneNumbers.Should().ContainSingle().Which;
        phone.Id.Should().Be(5.ToGuid());
        phone.PersonId.Should().Be(person.Id);
        phone.Number.Should().Be("+15550100");
        phone.IsVerified.Should().BeFalse();
        phone.IsPrimary.Should().BeTrue();
        phone.CreatedById.Should().Be(user.Id);
        phone.ModifiedById.Should().Be(user.Id);
    }

    [Theory]
    // the browser's value is the user's own
    [InlineData(null, "nl-NL", "nl-NL", ValueSource.User, null, "Europe/Amsterdam", "Europe/Amsterdam", ValueSource.User)]
    [InlineData(null, "nl_NL", "nl-NL", ValueSource.User, null, "Asia/Calcutta", "Asia/Calcutta", ValueSource.User)] // normalized as the one of a token; an old name
    // the token wins, for each value separately
    [InlineData("en-GB", "nl-NL", "en-GB", ValueSource.IdentityProvider, null, "Europe/Amsterdam", "Europe/Amsterdam", ValueSource.User)]
    [InlineData(null, "nl-NL", "nl-NL", ValueSource.User, "Europe/London", "Europe/Amsterdam", "Europe/London", ValueSource.IdentityProvider)]
    // nothing usable
    [InlineData(null, null, null, ValueSource.User, null, null, null, ValueSource.User)]
    [InlineData(null, "", null, ValueSource.User, null, " ", null, ValueSource.User)]
    public async Task Handle_ValuesOfTheBrowser_UsedWhereTheTokenHasNone(string? tokenLocale, string? browserLocale, string? expectedLocale, ValueSource expectedLocaleSource, string? tokenTimeZone, string? browserTimeZone, string? expectedTimeZone, ValueSource expectedTimeZoneSource)
    {
        // arrange
        Person? person = null;
        UserIdentity? userIdentity = null;
        _dbContext.Setup(x => x.People.Add(It.IsAny<Person>())).Callback<Person>(x => person = x);
        _dbContext.Setup(x => x.UserIdentities.Add(It.IsAny<UserIdentity>())).Callback<UserIdentity>(x => userIdentity = x);
        var profile = IdentityProviderProfile.Create(null, null, null, tokenLocale, tokenTimeZone, null, false, null, false, null);

        // act
        var result = await Handle(profile, locale: browserLocale, timeZone: browserTimeZone);

        // assert
        result.IsSuccess.Should().BeTrue();
        (person!.Locale, person.LocaleSource, person.TimeZone, person.TimeZoneSource).Should().Be((expectedLocale, expectedLocaleSource, expectedTimeZone, expectedTimeZoneSource));
        userIdentity!.ProfileHash.Should().Be(profile.Hash); // without the browser's values
        _logger.Collector.GetSnapshot().Should().NotContain(x => x.Message.Contains("dropped", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Handle_InvalidValueInTokenAndValidOneOfTheBrowser_BrowsersValueUsed()
    {
        // arrange
        Person? person = null;
        _dbContext.Setup(x => x.People.Add(It.IsAny<Person>())).Callback<Person>(x => person = x);
        var profile = IdentityProviderProfile.Create(null, null, null, "not a locale!", null, null, false, null, false, null);

        // act
        var result = await Handle(profile, locale: "nl-NL");

        // assert
        result.IsSuccess.Should().BeTrue();
        (person!.Locale, person.LocaleSource).Should().Be(("nl-NL", ValueSource.User));
    }

    [Fact]
    public async Task Handle_InvalidValuesOfTheBrowser_RegisteredWithoutThemAndOnlyTheirNamesLogged()
    {
        // arrange
        Person? person = null;
        _dbContext.Setup(x => x.People.Add(It.IsAny<Person>())).Callback<Person>(x => person = x);
        var tooLong = "Secret/" + new string('a', Person.MaxLengthTimeZone);

        // act
        var result = await Handle(locale: "secret locale!", timeZone: tooLong);

        // assert
        result.IsSuccess.Should().BeTrue();
        (person!.Locale, person.TimeZone).Should().Be((null, null));
        _logger.Collector.GetSnapshot().Should().ContainSingle(x => x.Message.Contains("dropped", StringComparison.Ordinal)).Which.Message.Should().Contain("Locale, TimeZone");
        _logger.Collector.GetSnapshot().Should().NotContain(x => x.Message.Contains("secret", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ToString_ValuesOfTheBrowser_NotContained()
    {
        var request = new RegisterUserRequest { Identity = _identity, Model = new RegisterUser { Username = Username, Locale = "xx-SECRET", TimeZone = "Secret/Zone" } };

        request.ToString().Should().NotContainEquivalentOf("secret").And.Contain($"Username = {Username}, Locale = set, TimeZone = set"); // as logged by the logging behavior
        new RegisterUser { Username = Username }.ToString().Should().Contain("Locale = not set, TimeZone = not set");
    }

    [Fact]
    public async Task Handle_LoginAlreadyRegistered_ConflictFailureResult()
    {
        // arrange
        _userIdentities.Add(NewUserIdentity());

        // act
        var result = await Handle();

        // assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.AlreadyRegistered);
        _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task Handle_UsernameExists_ConflictFailureResult()
    {
        // arrange
        _users.Add(new User { PersonId = Guid.CreateVersion7(), Username = Username });

        // act
        var result = await Handle();

        // assert
        result.IsSuccess.Should().BeFalse();
        var error = result.Error.Should().BeOfType<ConflictError>().Which;
        error.Reason.Should().Be(ConflictReason.UsernameExists);
        error.Message.Should().Contain(Username);
        _dbContext.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ConcurrentRequestSavedFirst_ConflictFailureResult(bool sameLogin)
    {
        // arrange
        _dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Callback(() =>
            {
                if (sameLogin) _userIdentities.Add(NewUserIdentity());
                else _users.Add(new User { PersonId = Guid.CreateVersion7(), Username = Username });
            })
            .ThrowsAsync(new UniqueConstraintException("unique constraint violated"));

        // act
        var result = await Handle();

        // assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(sameLogin ? ConflictReason.AlreadyRegistered : ConflictReason.UsernameExists);
    }

    [Fact]
    public async Task Handle_OtherUniqueConstraintViolatedOnSave_ExceptionNotHandled()
    {
        // arrange
        _dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new UniqueConstraintException("unique constraint violated"));

        // act
        var act = () => Handle();

        // assert
        await act.Should().ThrowExactlyAsync<UniqueConstraintException>();
    }

    private Task<Result<UserModel>> Handle(IdentityProviderProfile? profile = null, string? locale = null, string? timeZone = null)
    {
        var handler = new RegisterUserRequestHandler(logger: _logger, dbContext: _dbContext.Object, timeProvider: TimeProvider.System);
        return handler.Handle(new RegisterUserRequest { Identity = _identity, Model = new RegisterUser { Username = Username, Locale = locale, TimeZone = timeZone }, Profile = profile ?? IdentityProviderProfile.Empty }, TestContext.Current.CancellationToken);
    }

    private static UserIdentity NewUserIdentity() => new() { Issuer = _identity.Issuer, Subject = _identity.Subject };
}
