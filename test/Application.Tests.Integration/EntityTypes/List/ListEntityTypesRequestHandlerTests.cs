using AwesomeAssertions;
using Desic.Application.Common.Models;
using Desic.Application.EntityTypes;
using Desic.Application.EntityTypes.List;
using Desic.Domain.EntityTypes;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.EntityTypes.List;

public class ListEntityTypesRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    [Fact]
    public async Task ListEntityTypesRequestSend_ValidRequestWithCount1_1EntityTypeReturned()
    {
        // arrange
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var request = new ListEntityTypesRequest
        {
            Pagination = new Pagination
            {
                Count = 1,
                IncludeTotalCount = true,
                StartIndex = 0,
            },
        };

        // act
        var result = await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Items.Count.Should().Be(1);
        result.Value.TotalCount.Should().BeGreaterThan(1);
    }

    [Fact]
    public async Task ListEntityTypesRequestSend_ValidRequestWithNonDefaultStartIndexCountAndOrderingMethod_ExpectedResultsOrderedCorrectly()
    {
        // arrange
        var count = 3; // there needs to be at least this number of seeded entity types for this test to work correctly, see Desic.Domain.EntityTypes.SystemEntityTypes
        var startIndex = 1;
        var allOrderedByKeyDesc = SystemEntityTypes.AllAsEntities().AsQueryable().OrderByDescending(x => x.Key).SelectToModel().ToList();
        var expected = new ListEntityTypesResult
        {
            StartIndex = startIndex,
            TotalCount = null,
            Items = [.. allOrderedByKeyDesc.Take(startIndex..(startIndex + count))],
        };
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var request = new ListEntityTypesRequest
        {
            Pagination = new Pagination
            {
                Count = count,
                IncludeTotalCount = false,
                StartIndex = startIndex,
            },
            OrderingMethod = new OrderingMethod<EntityTypesOrderingProperty>
            {
                OrderBy =
                [
                    new OrderBy<EntityTypesOrderingProperty> { Ascending = false, Property = EntityTypesOrderingProperty.Key }
                ],
            },
        };

        // act
        var result = await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Should().BeEquivalentTo(expected, opt => opt.WithStrictOrderingFor(x => x.Items));
    }

    [Fact]
    public async Task ListEntityTypesRequestSend_ValidRequestWithFilter_ExpectedResult()
    {
        // arrange
        var expectedEntityType = new Application.EntityTypes.EntityTypeModel(SystemEntityTypes.Label.ToEntity());
        var expected = new ListEntityTypesResult
        {
            StartIndex = 0,
            TotalCount = null,
            Items = [expectedEntityType],
        };
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        var request = new ListEntityTypesRequest
        {
            Pagination = new Pagination
            {
                IncludeTotalCount = false,
            },
            Filter = new() { Name = expectedEntityType.Name },
        };

        // act
        var result = await mediator.Send(request: request, cancellationToken: TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Should().BeEquivalentTo(expected, opt => opt.WithStrictOrderingFor(x => x.Items));
    }

    [Fact]
    public async Task ListEntityTypesRequestSend_IdOrPartOfName_ExpectedResult()
    {
        (await GetKeys(new EntityTypesFilter { Id = [SystemEntityTypes.Label.Id] })).Should().Equal(SystemEntityTypes.Label.Key);
        (await GetKeys(new EntityTypesFilter { NameContains = "PERMISSION" })).Should().Equal(SystemEntityTypes.RolePermission.Key, SystemEntityTypes.UserPermission.Key);

        async Task<IEnumerable<string>> GetKeys(EntityTypesFilter filter)
            => (await ServiceProvider.GetRequiredService<IMediator>().Send(new ListEntityTypesRequest { Filter = filter }, TestContext.Current.CancellationToken)).Value.Items.Select(x => x.Key);
    }

    [Fact]
    public async Task ListEntityTypesRequestSend_KeyOrName_OnlyFoundWithTheSameCapitals()
    {
        var (key, name) = (SystemEntityTypes.Label.Key, SystemEntityTypes.Label.Name);
        (await GetKeys(new EntityTypesFilter { Key = key })).Should().Equal(key);
        (await GetKeys(new EntityTypesFilter { Key = WithOtherCapitals(key) })).Should().BeEmpty();
        (await GetKeys(new EntityTypesFilter { Name = name })).Should().Equal(key);
        (await GetKeys(new EntityTypesFilter { Name = WithOtherCapitals(name) })).Should().BeEmpty();

        static string WithOtherCapitals(string text) => string.Concat(text.Select(x => char.IsUpper(x) ? char.ToLowerInvariant(x) : char.ToUpperInvariant(x)));
        async Task<IEnumerable<string>> GetKeys(EntityTypesFilter filter)
            => (await ServiceProvider.GetRequiredService<IMediator>().Send(new ListEntityTypesRequest { Filter = filter }, TestContext.Current.CancellationToken)).Value.Items.Select(x => x.Key);
    }
}