using AwesomeAssertions;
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
}
