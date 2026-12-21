using AwesomeAssertions;
using Desic.Application.Common.Models;
using Desic.Application.People;
using Desic.Application.People.List;
using Desic.Domain.People;
using Desic.Domain.Users;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Desic.Application.Tests.Unit.People.List;

public class ListPeopleRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private static readonly DateTime _createdOn = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private readonly ListPeopleRequestHandler _handler;

    public ListPeopleRequestHandlerTests() : base(o => new(o))
    {
        DbContext.People.AddRange(
            new Person { Id = 1.ToGuid(), CreatedOn = _createdOn.AddDays(2), ModifiedOn = _createdOn.AddDays(5), DisplayName = "Carol Display", GivenName = "Carol", FamilyName = "Zeta" },
            new Person { Id = 2.ToGuid(), CreatedOn = _createdOn.AddDays(1), ModifiedOn = _createdOn.AddDays(3), DisplayName = "Alice Display", GivenName = "Alice", FamilyName = "Yankee" },
            new Person { Id = 3.ToGuid(), CreatedOn = _createdOn, ModifiedOn = _createdOn.AddDays(4) }); // no names
        DbContext.Users.Add(new User { Id = 11.ToGuid(), PersonId = 1.ToGuid(), Username = "carol" });
        DbContext.SaveChanges();
        _handler = new ListPeopleRequestHandler(NullLogger<ListPeopleRequestHandler>.Instance, DbContext);
    }

    [Fact]
    public async Task Handle_Defaults_AllOrderedByDisplayNameWithoutNamesFirst() => (await ListIds(new() { CurrentUser = TestCallers.Nobody })).Should().Equal(3.ToGuid(), 2.ToGuid(), 1.ToGuid());

    [Fact]
    public async Task Handle_Defaults_ViewsWithUserIdOnlyForPeopleWithUser()
    {
        var items = (await _handler.Handle(new ListPeopleRequest { CurrentUser = TestCallers.Nobody }, TestContext.Current.CancellationToken)).Value.Items;

        items.Select(x => x.UserId).Should().Equal(null, null, 11.ToGuid());
        items.Last().Should().BeEquivalentTo(new PersonView(DbContext.People.Single(x => x.Id == 1.ToGuid())) { DisplayName = "Carol Display", GivenName = "Carol", FamilyName = "Zeta", UserId = 11.ToGuid() });
    }

    [Fact]
    public async Task Handle_NoPeople_EmptyPage()
    {
        DbContext.Users.RemoveRange(DbContext.Users);
        DbContext.People.RemoveRange(DbContext.People);
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await _handler.Handle(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Pagination = new Pagination { IncludeTotalCount = true } }, TestContext.Current.CancellationToken);

        result.Value.Items.Should().BeEmpty();
        result.Value.TotalCount.Should().Be(0);
    }

    [Theory]
    [InlineData(PeopleOrderingProperty.CreatedOn, 3, 2, 1)]
    [InlineData(PeopleOrderingProperty.DisplayName, 3, 2, 1)]
    [InlineData(PeopleOrderingProperty.FamilyName, 3, 2, 1)]
    [InlineData(PeopleOrderingProperty.GivenName, 3, 2, 1)]
    [InlineData(PeopleOrderingProperty.Id, 1, 2, 3)]
    [InlineData(PeopleOrderingProperty.ModifiedOn, 2, 3, 1)]
    public async Task Handle_OrderedByProperty_ExpectedOrder(PeopleOrderingProperty property, params int[] expected)
        => (await ListIds(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, OrderingMethod = new() { OrderBy = [new() { Property = property }] } })).Should().Equal(expected.Select(x => x.ToGuid()));

    [Fact]
    public async Task Handle_OrderedByNullableNameDescending_NullsLast()
        => (await ListIds(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, OrderingMethod = new() { OrderBy = [new() { Ascending = false, Property = PeopleOrderingProperty.GivenName }] } })).Should().Equal(1.ToGuid(), 2.ToGuid(), 3.ToGuid());

    [Fact]
    public async Task Handle_Pagination_RequestedItemsAndTotalCount()
    {
        var result = await _handler.Handle(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Pagination = new Pagination { Count = 1, IncludeTotalCount = true, StartIndex = 1 } }, TestContext.Current.CancellationToken);

        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(2.ToGuid());
        result.Value.TotalCount.Should().Be(3);
    }

    [Fact]
    public async Task Handle_CountAboveMaximum_OnlyMaximumReturned()
    {
        DbContext.People.AddRange(Enumerable.Range(100, ListPeopleRequestHandler.MaximumAllowedCount).Select(x => new Person { Id = x.ToGuid() }));
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await _handler.Handle(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Pagination = new Pagination { Count = ListPeopleRequestHandler.MaximumAllowedCount * 5 } }, TestContext.Current.CancellationToken);

        result.Value.Items.Should().HaveCount(ListPeopleRequestHandler.MaximumAllowedCount);
    }

    [Theory]
    [InlineData("Carol", 1)] // display name and given name
    [InlineData("Alice Dis", 2)] // display name only as a part
    [InlineData("Zeta", 1)] // family name only
    [InlineData("Yank", 2)]
    [InlineData("nobody", 0)]
    public async Task Handle_NameContains_PeopleWithAMatchingName(string text, int expectedId)
        => (await ListIds(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { NameContains = text } })).Should().Equal(expectedId == 0 ? [] : [expectedId.ToGuid()]);

    [Fact]
    public async Task Handle_NameContainsEachOfTheThreeNames_Matches()
    {
        DbContext.People.Add(new Person { Id = 4.ToGuid(), DisplayName = "Only Display" });
        DbContext.People.Add(new Person { Id = 5.ToGuid(), GivenName = "OnlyGiven" });
        DbContext.People.Add(new Person { Id = 6.ToGuid(), FamilyName = "OnlyFamily" });
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        (await ListIds(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { NameContains = "Only Display" } })).Should().Equal(4.ToGuid());
        (await ListIds(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { NameContains = "OnlyGiven" } })).Should().Equal(5.ToGuid());
        (await ListIds(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { NameContains = "OnlyFamily" } })).Should().Equal(6.ToGuid());
        (await ListIds(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { NameContains = "Only" } })).Should().BeEquivalentTo([4.ToGuid(), 5.ToGuid(), 6.ToGuid()]);
    }

    [Fact]
    public async Task Handle_FilterOnIdAndHasUser_OnlyMatchingPeople()
    {
        (await ListIds(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { Id = [2.ToGuid()] } })).Should().Equal(2.ToGuid());
        (await ListIds(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { HasUser = true } })).Should().Equal(1.ToGuid());
        (await ListIds(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { HasUser = false } })).Should().Equal(3.ToGuid(), 2.ToGuid());
        (await ListIds(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { HasUser = true, NameContains = "Alice" } })).Should().BeEmpty();
    }

    // not with the database of the other tests, since that may already return the people ordered by id
    [Fact]
    public void OrderBy_EqualValues_OrderedById()
    {
        var people = Enumerable.Range(1, 3).Reverse().Select(x => new Person { Id = x.ToGuid(), GivenName = "Same" }).AsQueryable();
        people.OrderBy(new OrderingMethod<PeopleOrderingProperty> { OrderBy = [new() { Property = PeopleOrderingProperty.GivenName }] }).Select(x => x.Id).Should().Equal(1.ToGuid(), 2.ToGuid(), 3.ToGuid());
    }

    private async Task<IEnumerable<Guid>> ListIds(ListPeopleRequest request) => (await _handler.Handle(request, TestContext.Current.CancellationToken)).Value.Items.Select(x => x.Id);
}
