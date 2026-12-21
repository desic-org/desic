using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Common.Models;
using Desic.Application.People;
using Desic.Application.People.List;
using Desic.Domain.People;
using Desic.Infrastructure.Data.TestData.People;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.People.List;

public class ListPeopleRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    // also verifies that the database accepts each property together with the id that is added at the end, including the id itself,
    // and that people without names (null) are not repeated or missing between pages
    [Theory]
    [InlineData(PeopleOrderingProperty.CreatedOn)]
    [InlineData(PeopleOrderingProperty.DeletedOn)]
    [InlineData(PeopleOrderingProperty.DisplayName)]
    [InlineData(PeopleOrderingProperty.FamilyName)]
    [InlineData(PeopleOrderingProperty.GivenName)]
    [InlineData(PeopleOrderingProperty.Id)]
    [InlineData(PeopleOrderingProperty.ModifiedOn)]
    public async Task ListPeopleRequestSend_OnePerPage_EveryPersonReturnedOnceExceptDeleted(PeopleOrderingProperty property)
    {
        // arrange
        await AddPeopleWithoutNames();
        var orderingMethod = new OrderingMethod<PeopleOrderingProperty> { OrderBy = [new() { Ascending = false, Property = property }] };
        var all = (await Send(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, OrderingMethod = orderingMethod, Pagination = new Pagination { Count = 100, IncludeTotalCount = true } })).Value;

        // act
        var ids = new List<Guid>();
        for (var i = 0; i < all.TotalCount; ++i)
        {
            var page = await Send(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, OrderingMethod = orderingMethod, Pagination = new Pagination { Count = 1, StartIndex = i } });
            ids.Add(page.Value.Items.Should().ContainSingle().Which.Id);
        }

        // assert
        ids.Should().OnlyHaveUniqueItems().And.Equal(all.Items.Select(x => x.Id));
        ids.Should().Contain(TestUsers.User01Active.PersonId).And.NotContain(TestUsers.User03DeletedInactive.PersonId);
    }

    [Fact]
    public async Task ListPeopleRequestSend_ContactsWithoutUser_ExpectedViewsWithoutUserId()
    {
        // arrange
        var request = new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { HasUser = false, NameContains = "Contact" }, OrderingMethod = new() { OrderBy = [new() { Property = PeopleOrderingProperty.FamilyName }] } };

        // act
        var result = await Send(request);

        // assert
        var expected = TestPeople.Contacts().Select(x => new PersonView(x) { DisplayName = x.DisplayName, GivenName = x.GivenName, FamilyName = x.FamilyName });
        result.Value.Items.Should().BeEquivalentTo(expected, x => x.WithStrictOrdering().Excluding(x => x.Created.By).Excluding(x => x.Modified.By)); // the process that seeded them
    }

    [Fact]
    public async Task ListPeopleRequestSend_PeopleWithUser_UserIdOfTheirUserAndNoDeletedPeople()
    {
        // act
        var result = await Send(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { HasUser = true, NameContains = "Predefined" }, Pagination = new Pagination { Count = 100 } });

        // assert
        result.Value.Items.Select(x => (x.Id, x.UserId)).Should().BeEquivalentTo(new[] { TestUsers.User01Active, TestUsers.User02Inactive, TestUsers.User04Active, TestUsers.User05Active }.Select(x => (x.PersonId, (Guid?)x.Id)));
    }

    [Fact]
    public async Task ListPeopleRequestSend_NameContainsDisplayNameGivenNameOrFamilyName_FindsThePerson()
    {
        // arrange
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var people = new[] { new Person { Id = dbContext.CreateSequentialGuid(), DisplayName = "Zq-display" }, new Person { Id = dbContext.CreateSequentialGuid(), GivenName = "Zq-given" }, new Person { Id = dbContext.CreateSequentialGuid(), FamilyName = "Zq-family" } };
        dbContext.People.AddRange(people);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act and assert
        foreach (var (text, person) in new[] { ("Zq-display", people[0]), ("Zq-given", people[1]), ("Zq-family", people[2]), ("ZQ-DISPLAY", people[0]), ("ZQ-GIVEN", people[1]), ("ZQ-FAMILY", people[2]) })
            (await Send(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { NameContains = text } })).Value.Items.Should().ContainSingle().Which.Id.Should().Be(person.Id);
        (await Send(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { NameContains = "Zq-" } })).Value.Items.Select(x => x.Id).Should().BeEquivalentTo(people.Select(x => x.Id));
    }

    [Fact]
    public async Task ListPeopleRequestSend_NameContainsWildcard_TakenLiterally()
    {
        // arrange
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var person = new Person { Id = dbContext.CreateSequentialGuid(), DisplayName = "100% some_one [x]" }; // the only one with these characters
        dbContext.People.Add(person);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act and assert
        foreach (var text in new[] { "%", "_", "[" })
            (await Send(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { NameContains = text } })).Value.Items.Should().ContainSingle(because: text).Which.Id.Should().Be(person.Id);
    }

    [Fact]
    public async Task ListPeopleRequestSend_NameContainsTurkishCapitalAsTyped_FindsThePerson() // SQL Server and .NET have another lowercase for this letter
    {
        // arrange
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var person = new Person { Id = dbContext.CreateSequentialGuid(), GivenName = "İbrahim" };
        dbContext.People.Add(person);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // act and assert
        (await Send(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { NameContains = "İbra" } })).Value.Items.Should().ContainSingle().Which.Id.Should().Be(person.Id);
    }

    [Fact]
    public async Task ListPeopleRequestSend_DeletedPerson_NotListed()
        => (await Send(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { Id = [TestUsers.User03DeletedInactive.PersonId] } })).Value.Items.Should().BeEmpty(); // exists (soft deleted) in seeded data

    [Fact]
    public async Task ListPeopleRequestSend_NameContainsTooLong_ValidationError()
        => (await Send(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { NameContains = new string('a', Person.MaxLengthDisplayName + 1) } })).Error.Should().BeOfType<ValidationError>();

    [Fact]
    public async Task ListPeopleRequestSend_SamePropertyTwice_ValidationError()
        => (await Send(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, OrderingMethod = new() { OrderBy = [new(), new()] } })).Error.Should().BeOfType<ValidationError>();

    private async Task AddPeopleWithoutNames()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        dbContext.People.AddRange(new Person { Id = dbContext.CreateSequentialGuid() }, new Person { Id = dbContext.CreateSequentialGuid() });
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<Result<ListPeopleResult>> Send(ListPeopleRequest request)
        => await ServiceProvider.GetRequiredService<IMediator>().Send(request, TestContext.Current.CancellationToken);
}
