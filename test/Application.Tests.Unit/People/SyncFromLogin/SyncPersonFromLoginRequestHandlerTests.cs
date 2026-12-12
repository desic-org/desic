using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.People.IdentityProvider;
using Desic.Application.People.SyncFromLogin;
using Desic.Application.Users.Current;
using Desic.Domain.People;
using Desic.Domain.UserIdentities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Desic.Application.Tests.Unit.People.SyncFromLogin;

public class SyncPersonFromLoginRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private static readonly DateTime Issued = new(2026, 12, 11, 10, 0, 0, DateTimeKind.Utc);
    private readonly FakeLogger<SyncPersonFromLoginRequestHandler> _logger = new();
    private readonly Person _person = new() { Id = Guid.CreateVersion7(), Version = Guid.CreateVersion7() };
    private readonly Person _otherPerson = new() { Id = Guid.CreateVersion7(), Version = Guid.CreateVersion7(), DisplayName = "Other Person", DisplayNameSource = ValueSource.User };
    private readonly UserIdentity _identity;
    private readonly CurrentUser _currentUser;

    public SyncPersonFromLoginRequestHandlerTests() : base(o => new(o))
    {
        _identity = new UserIdentity { Id = Guid.CreateVersion7(), Issuer = "https://issuer.test/", Subject = "subject", UserId = Guid.CreateVersion7(), ProfileHash = "old-hash", ProfileTokenIssuedOn = Issued };
        _currentUser = new CurrentUser(_identity.UserId, "username", new HashSet<string>()) { PersonId = _person.Id, LoginId = _identity.Id };
        DbContext.People.AddRange(_person, _otherPerson);
        DbContext.UserIdentities.Add(_identity);
        DbContext.SaveChanges();
        DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_NewerTokenWithOtherValues_PersonAndIdentityUpdated()
    {
        // arrange
        var profile = Profile(Issued.AddSeconds(1), displayName: "Ann Smith", email: "ann@example.com");
        var version = _person.Version;

        // act
        var result = await Handle(profile);

        // assert
        result.IsSuccess.Should().BeTrue();
        var person = await DbContext.People.AsNoTracking().SingleAsync(x => x.Id == _person.Id, TestContext.Current.CancellationToken);
        person.DisplayName.Should().Be("Ann Smith");
        person.DisplayNameSource.Should().Be(ValueSource.IdentityProvider);
        person.Version.Should().NotBe(version);
        (await DbContext.EmailAddresses.AsNoTracking().SingleAsync(x => x.PersonId == _person.Id, TestContext.Current.CancellationToken)).Address.Should().Be("ann@example.com");
        var identity = await DbContext.UserIdentities.AsNoTracking().SingleAsync(x => x.Id == _identity.Id, TestContext.Current.CancellationToken);
        identity.ProfileHash.Should().Be(profile.Hash);
        identity.ProfileTokenIssuedOn.Should().Be(Issued.AddSeconds(1));
        _logger.LogMessageExists("updated", level: LogLevel.Information).Should().BeTrue();
    }

    [Fact]
    public async Task Handle_Logs_NoValues()
    {
        // act
        await Handle(Profile(Issued.AddSeconds(1), displayName: "Ann Smith", email: "ann@example.com"));

        // assert
        _logger.Collector.GetSnapshot().Should().NotBeEmpty().And.NotContain(x => x.Message.Contains("Ann", StringComparison.Ordinal) || x.Message.Contains("example.com", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Handle_HashAlreadyApplied_NothingChanged()
    {
        // arrange
        var profile = Profile(Issued.AddSeconds(1), displayName: "Ann Smith");
        _identity.ProfileHash = profile.Hash;
        DbContext.UserIdentities.Update(_identity);
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DbContext.ChangeTracker.Clear();

        // act
        var result = await Handle(profile);

        // assert
        result.IsSuccess.Should().BeTrue();
        await AssertUnchanged(profile.Hash);
    }

    [Theory]
    [InlineData(-1)] // older
    [InlineData(0)] // issued in the same second
    public async Task Handle_TokenNotNewer_NothingChanged(int seconds)
    {
        // act
        var result = await Handle(Profile(Issued.AddSeconds(seconds), displayName: "Ann Smith"));

        // assert
        result.IsSuccess.Should().BeTrue();
        await AssertUnchanged();
    }

    [Fact]
    public async Task Handle_TokenWithoutIssueTimeAndOneStored_NothingChanged()
    {
        // act
        var result = await Handle(Profile(null, displayName: "Ann Smith"));

        // assert
        result.IsSuccess.Should().BeTrue();
        await AssertUnchanged();
    }

    [Fact]
    public async Task Handle_TokenWithoutIssueTimeAndNoneStored_AppliedAndIssueTimeStaysNull()
    {
        // arrange
        _identity.ProfileHash = null;
        _identity.ProfileTokenIssuedOn = null;
        DbContext.UserIdentities.Update(_identity);
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DbContext.ChangeTracker.Clear();
        var profile = Profile(null, displayName: "Ann Smith");

        // act
        var result = await Handle(profile);

        // assert
        result.IsSuccess.Should().BeTrue();
        (await DbContext.People.AsNoTracking().SingleAsync(x => x.Id == _person.Id, TestContext.Current.CancellationToken)).DisplayName.Should().Be("Ann Smith");
        var identity = await DbContext.UserIdentities.AsNoTracking().SingleAsync(x => x.Id == _identity.Id, TestContext.Current.CancellationToken);
        identity.ProfileHash.Should().Be(profile.Hash);
        identity.ProfileTokenIssuedOn.Should().BeNull();
    }

    [Fact]
    public async Task Handle_NewHashButPersonAlreadyHasTheValues_ValuesKeptAndVersionRenewed()
    {
        // arrange
        _person.DisplayName = "Ann Smith";
        _person.DisplayNameSource = ValueSource.IdentityProvider;
        DbContext.People.Update(_person);
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DbContext.ChangeTracker.Clear();
        var profile = Profile(Issued.AddSeconds(1), displayName: "Ann Smith");
        var version = _person.Version;

        // act
        var result = await Handle(profile);

        // assert
        result.IsSuccess.Should().BeTrue();
        var person = await DbContext.People.AsNoTracking().SingleAsync(x => x.Id == _person.Id, TestContext.Current.CancellationToken);
        person.DisplayName.Should().Be("Ann Smith");
        person.Version.Should().NotBe(version); // so that an older sync that read the person before this one fails
        (await DbContext.UserIdentities.AsNoTracking().SingleAsync(x => x.Id == _identity.Id, TestContext.Current.CancellationToken)).ProfileHash.Should().Be(profile.Hash);
        _logger.LogMessageExists("already had", level: LogLevel.Debug).Should().BeTrue();
    }

    [Fact]
    public async Task Handle_PersonDoesNotExist_SuccessWithWarningAndNothingChanged()
    {
        // arrange
        var currentUser = _currentUser with { PersonId = Guid.CreateVersion7() };

        // act
        var result = await Handle(Profile(Issued.AddSeconds(1), displayName: "Ann Smith"), currentUser);

        // assert
        result.IsSuccess.Should().BeTrue();
        _logger.LogMessageExists("not found", level: LogLevel.Warning).Should().BeTrue();
        (await DbContext.UserIdentities.AsNoTracking().SingleAsync(x => x.Id == _identity.Id, TestContext.Current.CancellationToken)).ProfileHash.Should().Be("old-hash");
    }

    [Fact]
    public async Task Handle_Always_OtherPersonNotChanged()
    {
        // act
        await Handle(Profile(Issued.AddSeconds(1), displayName: "Ann Smith", email: "ann@example.com"));

        // assert
        var other = await DbContext.People.AsNoTracking().SingleAsync(x => x.Id == _otherPerson.Id, TestContext.Current.CancellationToken);
        other.DisplayName.Should().Be("Other Person");
        other.DisplayNameSource.Should().Be(ValueSource.User);
        other.Version.Should().Be(_otherPerson.Version);
        (await DbContext.EmailAddresses.AnyAsync(x => x.PersonId == _otherPerson.Id, TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Handle_Always_ChangeTrackerCleared()
    {
        // act
        await Handle(Profile(Issued.AddSeconds(1), displayName: "Ann Smith"));

        // assert
        DbContext.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_Cancelled_OperationCanceledExceptionAndNothingSaved()
    {
        // arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        // act
        var act = () => Handle(Profile(Issued.AddSeconds(1), displayName: "Ann Smith"), cancellationToken: cts.Token);

        // assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        DbContext.ChangeTracker.Entries().Should().BeEmpty();
        (await DbContext.UserIdentities.AsNoTracking().SingleAsync(x => x.Id == _identity.Id, TestContext.Current.CancellationToken)).ProfileHash.Should().Be("old-hash");
    }

    private async Task AssertUnchanged(string expectedHash = "old-hash")
    {
        var person = await DbContext.People.AsNoTracking().SingleAsync(x => x.Id == _person.Id, TestContext.Current.CancellationToken);
        person.DisplayName.Should().BeNull();
        person.Version.Should().Be(_person.Version);
        (await DbContext.EmailAddresses.AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
        var identity = await DbContext.UserIdentities.AsNoTracking().SingleAsync(x => x.Id == _identity.Id, TestContext.Current.CancellationToken);
        identity.ProfileHash.Should().Be(expectedHash);
        identity.ProfileTokenIssuedOn.Should().Be(Issued);
    }

    [Fact]
    public async Task Handle_ProfileWithDroppedValues_NamesLoggedWithoutTheValues()
    {
        // arrange
        var profile = IdentityProviderProfile.Create("Ann Smith", null, null, null, null, "not-an-address-secret", false, "+31 (0)6 1234 5678", false, Issued.AddSeconds(1));

        // act
        var result = await Handle(profile);

        // assert
        result.IsSuccess.Should().BeTrue();
        var messages = _logger.Collector.GetSnapshot().Where(x => x.Level == LogLevel.Debug && x.Message.Contains("dropped", StringComparison.Ordinal)).Select(x => x.Message).ToList();
        messages.Should().ContainSingle().Which.Should().Contain("EmailAddress").And.Contain("PhoneNumber");
        _logger.Collector.GetSnapshot().Should().OnlyContain(x => !x.Message.Contains("not-an-address-secret", StringComparison.Ordinal) && !x.Message.Contains("1234", StringComparison.Ordinal) && !x.Message.Contains("Ann Smith", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Handle_ProfileWithDroppedValuesNotToBeApplied_NothingLogged()
    {
        // arrange
        var profile = IdentityProviderProfile.Create(null, null, null, null, null, "not-an-address", false, null, false, Issued.AddSeconds(-1)); // older than the applied one

        // act
        await Handle(profile);

        // assert
        _logger.Collector.GetSnapshot().Should().NotContain(x => x.Message.Contains("dropped", StringComparison.Ordinal));
    }

    private static IdentityProviderProfile Profile(DateTime? issuedOn, string? displayName = null, string? email = null)
        => IdentityProviderProfile.Create(displayName, null, null, null, null, email, false, null, false, issuedOn);

    private Task<Result<Success>> Handle(IdentityProviderProfile profile, CurrentUser? currentUser = null, CancellationToken? cancellationToken = null)
        => new SyncPersonFromLoginRequestHandler(_logger, DbContext).Handle(new SyncPersonFromLoginRequest { CurrentUser = currentUser ?? _currentUser, Profile = profile }, cancellationToken ?? TestContext.Current.CancellationToken);
}
