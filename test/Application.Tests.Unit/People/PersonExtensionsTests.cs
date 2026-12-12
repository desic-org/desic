using AwesomeAssertions;
using Desic.Application.People;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;

namespace Desic.Application.Tests.Unit.People;

public class PersonExtensionsTests
{
    [Fact]
    public void ToModel_NullLists_StayNull()
    {
        var model = new Person { Id = Guid.CreateVersion7() }.ToModel(userId: null, emailAddresses: null, phoneNumbers: null);

        model.EmailAddresses.Should().BeNull();
        model.PhoneNumbers.Should().BeNull();
        model.UserId.Should().BeNull();
    }

    [Fact]
    public void ToModel_AllValues_Mapped()
    {
        var person = new Person { Id = Guid.CreateVersion7(), DisplayName = "d", DisplayNameSource = ValueSource.IdentityProvider, GivenName = "g", FamilyName = "f", FamilyNameSource = ValueSource.User, Locale = "en-US", LocaleSource = ValueSource.IdentityProvider, TimeZone = "Europe/Paris", Version = Guid.CreateVersion7() };
        var userId = Guid.CreateVersion7();

        var model = person.ToModel(userId, [new EmailAddress { Id = Guid.CreateVersion7(), Address = "a@b.c", IsVerified = true, Source = ValueSource.IdentityProvider }], []);

        model.Id.Should().Be(person.Id);
        (model.DisplayName, model.DisplayNameSource, model.GivenName, model.FamilyName, model.Locale, model.LocaleSource, model.TimeZone, model.Version, model.UserId).Should().Be(("d", ValueSource.IdentityProvider, "g", "f", "en-US", ValueSource.IdentityProvider, "Europe/Paris", person.Version, userId));
        model.EmailAddresses.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Address = "a@b.c", IsPrimary = false, IsVerified = true, Source = ValueSource.IdentityProvider });
        model.PhoneNumbers.Should().BeEmpty();
    }

    [Fact]
    public void ToModel_Rows_PrimaryFirstThenByValue()
    {
        var model = new Person { Id = Guid.CreateVersion7() }.ToModel(null, [], [new PhoneNumber { Number = "+3" }, new PhoneNumber { Number = "+2", IsPrimary = true }, new PhoneNumber { Number = "+1" }]);

        model.PhoneNumbers!.Select(x => x.Number).Should().Equal("+2", "+1", "+3");
    }
}
