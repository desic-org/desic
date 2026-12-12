using AwesomeAssertions;
using Desic.Application.People.IdentityProvider;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;
using Microsoft.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.People.IdentityProvider;

public class PersonProfileUpdaterTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private readonly Person _person = new() { Id = Guid.CreateVersion7(), Version = Guid.CreateVersion7() };
    private readonly List<EmailAddress> _emailAddresses = [];
    private readonly List<PhoneNumber> _phoneNumbers = [];

    public PersonProfileUpdaterTests() : base(o => new(o))
    {
    }

    [Fact]
    public void Apply_NewPersonAndFullProfile_ValuesSetFromIdentityProviderAndRowsAdded()
    {
        // arrange
        var profile = Profile(displayName: "Ann Smith", givenName: "Ann", familyName: "Smith", locale: "en-GB", timeZone: "Europe/London",
            email: "Ann@Example.com", emailVerified: true, phone: "+15550100", phoneVerified: true);
        var version = _person.Version;

        // act
        var changed = DbContext.Apply(_person, _emailAddresses, _phoneNumbers, profile, isNew: true);

        // assert
        changed.Should().BeTrue();
        _person.DisplayName.Should().Be("Ann Smith");
        _person.DisplayNameSource.Should().Be(ValueSource.IdentityProvider);
        _person.GivenName.Should().Be("Ann");
        _person.GivenNameSource.Should().Be(ValueSource.IdentityProvider);
        _person.FamilyName.Should().Be("Smith");
        _person.FamilyNameSource.Should().Be(ValueSource.IdentityProvider);
        _person.Locale.Should().Be("en-GB");
        _person.LocaleSource.Should().Be(ValueSource.IdentityProvider);
        _person.TimeZone.Should().Be("Europe/London");
        _person.TimeZoneSource.Should().Be(ValueSource.IdentityProvider);
        _person.Version.Should().Be(version); // a new person gets its version when saved
        var email = _emailAddresses.Should().ContainSingle().Which;
        email.PersonId.Should().Be(_person.Id);
        email.Id.Should().NotBeEmpty();
        email.Address.Should().Be("Ann@Example.com");
        email.IsPrimary.Should().BeTrue();
        email.IsVerified.Should().BeTrue();
        email.Source.Should().Be(ValueSource.IdentityProvider);
        DbContext.Entry(email).State.Should().Be(EntityState.Added);
        var phone = _phoneNumbers.Should().ContainSingle().Which;
        phone.PersonId.Should().Be(_person.Id);
        phone.Number.Should().Be("+15550100");
        phone.IsPrimary.Should().BeTrue();
        phone.IsVerified.Should().BeTrue();
        phone.Source.Should().Be(ValueSource.IdentityProvider);
        DbContext.Entry(phone).State.Should().Be(EntityState.Added);
    }

    [Fact]
    public void Apply_EmailWithoutVerifiedClaim_UnverifiedPrimaryRow()
    {
        // act
        DbContext.Apply(_person, _emailAddresses, _phoneNumbers, Profile(email: "ann@example.com"), isNew: true);

        // assert
        var email = _emailAddresses.Should().ContainSingle().Which;
        email.IsVerified.Should().BeFalse();
        email.IsPrimary.Should().BeTrue();
    }

    [Fact]
    public void Apply_UserValues_OverwrittenAndSourceIsIdentityProvider()
    {
        // arrange
        _person.DisplayName = "Own Name";
        _person.DisplayNameSource = ValueSource.User;
        _person.Locale = "nl";
        _person.LocaleSource = ValueSource.User;
        Track();

        // act
        var changed = DbContext.Apply(_person, _emailAddresses, _phoneNumbers, Profile(displayName: "Ann Smith", locale: "en"), isNew: false);

        // assert
        changed.Should().BeTrue();
        _person.DisplayName.Should().Be("Ann Smith");
        _person.DisplayNameSource.Should().Be(ValueSource.IdentityProvider);
        _person.Locale.Should().Be("en");
        _person.LocaleSource.Should().Be(ValueSource.IdentityProvider);
    }

    [Fact]
    public void Apply_ChangedExistingPerson_NewVersionAndPersonModified()
    {
        // arrange
        _person.DisplayName = "Own Name";
        Track();
        var version = _person.Version;

        // act
        DbContext.Apply(_person, _emailAddresses, _phoneNumbers, Profile(displayName: "Ann Smith"), isNew: false);

        // assert
        _person.Version.Should().NotBe(version);
        DbContext.Entry(_person).State.Should().Be(EntityState.Modified);
    }

    [Fact]
    public void Apply_ValueMissing_KeptAndReleasedToUser()
    {
        // arrange
        _person.GivenName = "Ann";
        _person.GivenNameSource = ValueSource.IdentityProvider;
        _person.FamilyName = "Smith";
        _person.FamilyNameSource = ValueSource.User;
        Track();

        // act
        var changed = DbContext.Apply(_person, _emailAddresses, _phoneNumbers, Profile(), isNew: false);

        // assert
        changed.Should().BeTrue();
        _person.GivenName.Should().Be("Ann");
        _person.GivenNameSource.Should().Be(ValueSource.User);
        _person.FamilyName.Should().Be("Smith");
        _person.FamilyNameSource.Should().Be(ValueSource.User);
    }

    [Fact]
    public void Apply_EmailAndPhoneMissing_ProviderRowsReleasedAndUnverified()
    {
        // arrange
        var email = Email("ann@example.com", ValueSource.IdentityProvider, verified: true, primary: true);
        var phone = Phone("+15550100", ValueSource.IdentityProvider, verified: true, primary: true);
        Track();

        // act
        var changed = DbContext.Apply(_person, _emailAddresses, _phoneNumbers, Profile(), isNew: false);

        // assert
        changed.Should().BeTrue();
        _emailAddresses.Should().Equal(email);
        email.Source.Should().Be(ValueSource.User);
        email.IsVerified.Should().BeFalse();
        email.IsPrimary.Should().BeTrue();
        _phoneNumbers.Should().Equal(phone);
        phone.Source.Should().Be(ValueSource.User);
        phone.IsVerified.Should().BeFalse();
    }

    [Fact]
    public void Apply_EmailEqualToUserRowInOtherCase_RowBecomesProviderRowWithTokenText()
    {
        // arrange
        var email = Email("ann@example.com", ValueSource.User, verified: false, primary: true);
        Track();

        // act
        var changed = DbContext.Apply(_person, _emailAddresses, _phoneNumbers, Profile(email: "Ann@Example.com", emailVerified: true), isNew: false);

        // assert
        changed.Should().BeTrue();
        _emailAddresses.Should().Equal(email); // no row added
        email.Address.Should().Be("Ann@Example.com");
        email.Source.Should().Be(ValueSource.IdentityProvider);
        email.IsVerified.Should().BeTrue();
        email.IsPrimary.Should().BeTrue();
        DbContext.Entry(email).State.Should().Be(EntityState.Modified);
    }

    [Fact]
    public void Apply_ChangedEmail_OldProviderRowRemovedAndNewRowAdded()
    {
        // arrange
        var old = Email("old@example.com", ValueSource.IdentityProvider, verified: true, primary: false);
        var other = Email("other@example.com", ValueSource.User, verified: false, primary: true);
        Track();

        // act
        var changed = DbContext.Apply(_person, _emailAddresses, _phoneNumbers, Profile(email: "new@example.com", emailVerified: true), isNew: false);

        // assert
        changed.Should().BeTrue();
        DbContext.Entry(old).State.Should().Be(EntityState.Deleted);
        _emailAddresses.Should().HaveCount(2).And.NotContain(old).And.Contain(other);
        var added = _emailAddresses.Single(x => x != other);
        added.Address.Should().Be("new@example.com");
        added.Source.Should().Be(ValueSource.IdentityProvider);
        added.IsVerified.Should().BeTrue();
        added.IsPrimary.Should().BeFalse(); // another row is primary
        DbContext.Entry(added).State.Should().Be(EntityState.Added);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Apply_EmailEqualToOtherRowThanProviderRow_OtherRowIsTheOnlyProviderRowAndPrimary(bool verified)
    {
        // arrange
        var old = Email("old@example.com", ValueSource.IdentityProvider, verified: true, primary: true);
        var other = Email("other@example.com", ValueSource.User, verified: false, primary: false);
        Track();

        // act
        var changed = DbContext.Apply(_person, _emailAddresses, _phoneNumbers, Profile(email: "Other@Example.com", emailVerified: verified), isNew: false);

        // assert
        changed.Should().BeTrue();
        DbContext.Entry(old).State.Should().Be(EntityState.Deleted);
        _emailAddresses.Should().Equal(other);
        other.Address.Should().Be("Other@Example.com");
        other.Source.Should().Be(ValueSource.IdentityProvider);
        other.IsVerified.Should().Be(verified);
        other.IsPrimary.Should().BeTrue();
        _emailAddresses.Count(x => x.Source == ValueSource.IdentityProvider).Should().Be(1);
        _emailAddresses.Count(x => x.IsPrimary).Should().Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Apply_PhoneEqualToOtherRowThanProviderRow_OtherRowIsTheOnlyProviderRowAndPrimary(bool verified)
    {
        // arrange
        var old = Phone("+15550100", ValueSource.IdentityProvider, verified: true, primary: true);
        var other = Phone("+15550101", ValueSource.User, verified: false, primary: false);
        Track();

        // act
        var changed = DbContext.Apply(_person, _emailAddresses, _phoneNumbers, Profile(phone: "+15550101", phoneVerified: verified), isNew: false);

        // assert
        changed.Should().BeTrue();
        DbContext.Entry(old).State.Should().Be(EntityState.Deleted);
        _phoneNumbers.Should().Equal(other);
        other.Source.Should().Be(ValueSource.IdentityProvider);
        other.IsVerified.Should().Be(verified);
        other.IsPrimary.Should().BeTrue();
        _phoneNumbers.Count(x => x.Source == ValueSource.IdentityProvider).Should().Be(1);
        _phoneNumbers.Count(x => x.IsPrimary).Should().Be(1);
    }

    [Fact]
    public void Apply_ChangedEmailOfPrimaryProviderRow_NewRowBecomesPrimary()
    {
        // arrange
        var old = Email("old@example.com", ValueSource.IdentityProvider, verified: true, primary: true);
        Track();

        // act
        DbContext.Apply(_person, _emailAddresses, _phoneNumbers, Profile(email: "new@example.com"), isNew: false);

        // assert
        DbContext.Entry(old).State.Should().Be(EntityState.Deleted);
        var added = _emailAddresses.Should().ContainSingle().Which;
        added.Address.Should().Be("new@example.com");
        added.IsPrimary.Should().BeTrue();
        added.IsVerified.Should().BeFalse();
    }

    [Fact]
    public void Apply_ChangedPhone_OldProviderRowRemovedAndNewRowAdded()
    {
        // arrange
        var old = Phone("+15550100", ValueSource.IdentityProvider, verified: true, primary: true);
        Track();

        // act
        var changed = DbContext.Apply(_person, _emailAddresses, _phoneNumbers, Profile(phone: "+15550101"), isNew: false);

        // assert
        changed.Should().BeTrue();
        DbContext.Entry(old).State.Should().Be(EntityState.Deleted);
        var added = _phoneNumbers.Should().ContainSingle().Which;
        added.Number.Should().Be("+15550101");
        added.IsPrimary.Should().BeTrue();
        added.IsVerified.Should().BeFalse();
        added.Source.Should().Be(ValueSource.IdentityProvider);
    }

    [Fact]
    public void Apply_PhoneEqualToUserRow_RowBecomesProviderRowAndStaysPrimaryOrNot()
    {
        // arrange
        var primary = Phone("+15550100", ValueSource.User, verified: false, primary: true);
        var matching = Phone("+15550101", ValueSource.User, verified: false, primary: false);
        Track();

        // act
        DbContext.Apply(_person, _emailAddresses, _phoneNumbers, Profile(phone: "+15550101", phoneVerified: true), isNew: false);

        // assert
        _phoneNumbers.Should().Equal(primary, matching);
        matching.Source.Should().Be(ValueSource.IdentityProvider);
        matching.IsVerified.Should().BeTrue();
        matching.IsPrimary.Should().BeFalse(); // the primary moves only when none is left
        primary.IsPrimary.Should().BeTrue();
    }

    [Fact]
    public void Apply_VerifiedClaimChanges_RowFollowsClaim()
    {
        // arrange
        var email = Email("ann@example.com", ValueSource.IdentityProvider, verified: true, primary: true);
        Track();

        // act
        var changed = DbContext.Apply(_person, _emailAddresses, _phoneNumbers, Profile(email: "ann@example.com", emailVerified: false), isNew: false);

        // assert
        changed.Should().BeTrue();
        email.IsVerified.Should().BeFalse();
    }

    [Fact]
    public void Apply_NothingChanged_FalseAndVersionKept()
    {
        // arrange
        var profile = Profile(displayName: "Ann Smith", email: "ann@example.com", emailVerified: true, phone: "+15550100");
        DbContext.Apply(_person, _emailAddresses, _phoneNumbers, profile, isNew: true);
        Track();
        var version = _person.Version;

        // act
        var changed = DbContext.Apply(_person, _emailAddresses, _phoneNumbers, profile, isNew: false);

        // assert
        changed.Should().BeFalse();
        _person.Version.Should().Be(version);
        _emailAddresses.Should().HaveCount(1);
        _phoneNumbers.Should().HaveCount(1);
        DbContext.ChangeTracker.HasChanges().Should().BeFalse();
    }

    private static IdentityProviderProfile Profile(string? displayName = null, string? givenName = null, string? familyName = null, string? locale = null, string? timeZone = null,
        string? email = null, bool emailVerified = false, string? phone = null, bool phoneVerified = false)
        => IdentityProviderProfile.Create(displayName, givenName, familyName, locale, timeZone, email, emailVerified, phone, phoneVerified, null);

    private EmailAddress Email(string address, ValueSource source, bool verified, bool primary)
    {
        var row = new EmailAddress { Id = Guid.CreateVersion7(), PersonId = _person.Id, Address = address, Source = source, IsVerified = verified, IsPrimary = primary };
        _emailAddresses.Add(row);
        return row;
    }

    private PhoneNumber Phone(string number, ValueSource source, bool verified, bool primary)
    {
        var row = new PhoneNumber { Id = Guid.CreateVersion7(), PersonId = _person.Id, Number = number, Source = source, IsVerified = verified, IsPrimary = primary };
        _phoneNumbers.Add(row);
        return row;
    }

    // saves the person and the rows as they are, so that Apply works on stored (unchanged) entities
    private void Track()
    {
        DbContext.People.Add(_person);
        DbContext.EmailAddresses.AddRange(_emailAddresses.Where(x => DbContext.Entry(x).State == EntityState.Detached));
        DbContext.PhoneNumbers.AddRange(_phoneNumbers.Where(x => DbContext.Entry(x).State == EntityState.Detached));
        DbContext.SaveChanges();
    }
}
