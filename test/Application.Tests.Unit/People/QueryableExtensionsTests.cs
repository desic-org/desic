using AwesomeAssertions;
using Desic.Application.People;
using Desic.Domain.People;
using Desic.Domain.Users;
using Desic.Shared.Extensions;

namespace Desic.Application.Tests.Unit.People;

public class QueryableExtensionsTests
{
    private static readonly IQueryable<Person> _people = new[]
    {
        new Person { Id = 1.ToGuid(), DisplayName = "Ann Smith", GivenName = "Ann", FamilyName = "Smith" },
        new Person { Id = 2.ToGuid() },
    }.AsQueryable();

    private static readonly IQueryable<User> _users = new[] { new User { Id = 11.ToGuid(), PersonId = 1.ToGuid(), Username = "ann" } }.AsQueryable();

    [Fact]
    public void ApplyFilter_NoValues_Everyone() => _people.ApplyFilter(new PeopleFilter(), _users).Should().HaveCount(2);

    [Fact]
    public void ApplyFilter_HasUser_PeopleLinkedToAUserOrNot()
    {
        _people.ApplyFilter(new PeopleFilter { HasUser = true }, _users).Select(x => x.Id).Should().Equal(1.ToGuid());
        _people.ApplyFilter(new PeopleFilter { HasUser = false }, _users).Select(x => x.Id).Should().Equal(2.ToGuid());
    }

    [Fact]
    public void ApplyFilter_NameContainsAndPersonWithoutNames_NullNamesNeverMatch()
        => _people.ApplyFilter(new PeopleFilter { NameContains = "Smith" }, _users).Select(x => x.Id).Should().Equal(1.ToGuid());

    [Fact]
    public void SelectToView_PersonWithAndWithoutUser_UserIdOnlyForTheLinkedPerson()
    {
        var views = _people.SelectToView(_users).ToList();

        views.Single(x => x.Id == 1.ToGuid()).UserId.Should().Be(11.ToGuid());
        views.Single(x => x.Id == 2.ToGuid()).UserId.Should().BeNull();
    }
}
