using AwesomeAssertions;
using Desic.Domain.People;
using Desic.Infrastructure.Data.TestData.People;
using Desic.Infrastructure.Data.TestData.Users;

namespace Desic.Infrastructure.Tests.Unit.TestData.Users;

public class TestUsersTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(10)]
    public async Task Generate_SpecifiedCount_ExpectedResults(int count)
    {
        // act
        var results = await TestUsers.Generate(count: count, cancellationToken: TestContext.Current.CancellationToken).ToListAsync(cancellationToken: TestContext.Current.CancellationToken);

        // assert
        var stop = count < TestUsers.PredefinedCount ? count : TestUsers.PredefinedCount;
        for (var i = 1; i <= stop; ++i)
        {
            results[i - 1].Should().BeEquivalentTo(TestUsers.GetPredefined(sequentialId: i));
        }
        results.Count.Should().Be(count);
        for (var i = TestUsers.PredefinedCount; i <= count; ++i)
        {
            results[i - 1].Should().NotBeNull();
        }
    }

    [Fact]
    public async Task GetPerson_GeneratedUsers_PersonOfEachUserWithNames()
    {
        // arrange
        var users = await TestUsers.Generate(count: 8, cancellationToken: TestContext.Current.CancellationToken).ToListAsync(cancellationToken: TestContext.Current.CancellationToken);

        // act
        var people = users.Select((x, i) => TestUsers.GetPerson(x, sequentialId: i + 1)).ToList();

        // assert
        people.Select(x => x.Id).Should().Equal(users.Select(x => x.PersonId)).And.OnlyHaveUniqueItems();
        people.Select(x => x.Id).Should().Equal(Enumerable.Range(1, 8).Select(TestPeople.GetId));
        people[0].GivenName.Should().Be("Predefined");
        people[0].FamilyName.Should().Be("User 1");
        people[0].DisplayName.Should().Be("Predefined User 1");
        people[7].DisplayName.Should().Be("Random User 8");
        people.Should().OnlyContain(x => x.GivenName != null && x.FamilyName != null && x.DisplayName != null);
        for (var i = 0; i < users.Count; ++i)
        {
            people[i].CreatedOn.Should().Be(users[i].CreatedOn);
            people[i].ModifiedOn.Should().Be(users[i].ModifiedOn);
            people[i].CreatedById.Should().Be(users[i].CreatedById);
            people[i].DeletedOn.Should().Be(users[i].DeletedOn);
            people[i].DeletedById.Should().Be(users[i].DeletedById);
        }
        people[2].DeletedOn.Should().NotBeNull(); // predefined user 3 is deleted
    }

    [Fact]
    public async Task EmailAddressesAndPhoneNumbers_PredefinedUsers_OneEmailAddressEachAndPhoneNumbersForPeople1And4()
    {
        // arrange
        var users = await TestUsers.Generate(count: 8, cancellationToken: TestContext.Current.CancellationToken).ToListAsync(cancellationToken: TestContext.Current.CancellationToken);
        var people = users.Select((x, i) => TestUsers.GetPerson(x, sequentialId: i + 1)).ToList();

        // act
        var emailAddresses = people.Select((x, i) => TestPeople.EmailAddresses(x, i + 1).ToList()).ToList();
        var phoneNumbers = people.Select((x, i) => TestPeople.PhoneNumbers(x, i + 1).ToList()).ToList();

        // assert
        emailAddresses.Take(5).Should().OnlyContain(x => x.Count == 1);
        emailAddresses.Skip(5).Should().OnlyContain(x => x.Count == 0); // random users have none
        emailAddresses[0].Single().Should().BeEquivalentTo(new { Id = TestPeople.GetEmailAddressId(1), PersonId = people[0].Id, Address = "predefined-1@desic.test", IsPrimary = true, IsVerified = false, Source = ValueSource.User });
        phoneNumbers.Select(x => x.Count).Should().Equal(1, 0, 0, 1, 0, 0, 0, 0);
        phoneNumbers[3].Single().Should().BeEquivalentTo(new { Id = TestPeople.GetPhoneNumberId(4), PersonId = people[3].Id, Number = "+15550100004", IsPrimary = true, IsVerified = false });
        emailAddresses.SelectMany(x => x).Select(x => x.Id).Concat(phoneNumbers.SelectMany(x => x).Select(x => x.Id)).Should().OnlyHaveUniqueItems();
        people[2].DeletedOn.Should().NotBeNull();
        emailAddresses[2].Single().DeletedOn.Should().BeNull(); // stays when its person is deleted
        emailAddresses[0].Single().CreatedOn.Should().Be(people[0].CreatedOn);
    }

    [Fact]
    public void Contacts_Generated_ThreePeopleWithoutUserWithNamesAndAnEmailAddressEach()
    {
        // act
        var contacts = TestPeople.Contacts().ToList();

        // assert
        contacts.Select(x => x.Id).Should().Equal(Enumerable.Range(TestPeople.FirstContactSequentialId, 3).Select(TestPeople.GetId));
        contacts.Select(x => x.DisplayName).Should().Equal("Contact Person 1000000001", "Contact Person 1000000002", "Contact Person 1000000003");
        contacts.Should().OnlyContain(x => x.DeletedOn == null && x.CreatedById != Guid.Empty);
        for (var i = 0; i < 3; ++i) TestPeople.EmailAddresses(contacts[i], TestPeople.FirstContactSequentialId + i).Single().Address.Should().Be($"contact-{TestPeople.FirstContactSequentialId + i}@desic.test");
        TestPeople.PhoneNumbers(contacts[0], TestPeople.FirstContactSequentialId).Should().BeEmpty();
    }
}
