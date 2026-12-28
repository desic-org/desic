using AwesomeAssertions;
using Desic.Application.Common.Models;
using Desic.Application.EntityTypes;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;
using Desic.Shared.Extensions;

namespace Desic.Application.Tests.Unit.EntityTypes;

public class QueryableExtensionsTests
{
    [Fact]
    public void ApplyFilter_NoFilters_AllItemsReturned()
    {
        // arrange
        var expected = GetItems().ToList();
        var items = GetItems();
        var filter = new EntityTypesFilter();

        // act
        var result = QueryableExtensions.ApplyFilter(source: items.AsQueryable(), filter: filter).ToList();

        // assert
        result.Should().BeEquivalentTo(expected, opt => opt.WithStrictOrdering());
    }

    [Fact]
    public void ApplyFilter_FilterByKeyThatMatchesAnItem_MatchingItemReturned()
    {
        // arrange
        var expectedItem = ItemKey3NameC;
        var expected = new List<TestItem> { expectedItem };
        var items = GetItems();
        var filter = new EntityTypesFilter { Key = expectedItem.Key };

        // act
        var result = QueryableExtensions.ApplyFilter(source: items.AsQueryable(), filter: filter).ToList();

        // assert
        result.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public void ApplyFilter_FilterByKeyThatDoesNotMatchAnyItems_NoItemsReturned()
    {
        // arrange
        var expected = new List<TestItem>();
        var items = GetItems();
        var filter = new EntityTypesFilter { Key = "zzzz" }; // nonexistent value

        // act
        var result = QueryableExtensions.ApplyFilter(source: items.AsQueryable(), filter: filter).ToList();

        // assert
        result.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public void ApplyFilter_FilterByNameThatMatchesAnItem_MatchingItemReturned()
    {
        // arrange
        var expectedItem = ItemKey3NameC;
        var expected = new List<TestItem> { expectedItem };
        var items = GetItems();
        var filter = new EntityTypesFilter { Name = expectedItem.Name };

        // act
        var result = QueryableExtensions.ApplyFilter(source: items.AsQueryable(), filter: filter).ToList();

        // assert
        result.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public void ApplyFilter_FilterByNameThatDoesNotMatchAnyItems_NoItemsReturned()
    {
        // arrange
        var expected = new List<TestItem>();
        var items = GetItems();
        var filter = new EntityTypesFilter { Name = "DoesNotExist" }; // nonexistent value

        // act
        var result = QueryableExtensions.ApplyFilter(source: items.AsQueryable(), filter: filter).ToList();

        // assert
        result.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public void ApplyFilter_FilterByKeyAndNameThatMatchesAnItem_MatchingItemReturned()
    {
        // arrange
        var expectedItem = ItemKey3NameC;
        var expected = new List<TestItem> { expectedItem };
        var items = GetItems();
        var filter = new EntityTypesFilter { Key = expectedItem.Key, Name = expectedItem.Name };

        // act
        var result = QueryableExtensions.ApplyFilter(source: items.AsQueryable(), filter: filter).ToList();

        // assert
        result.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public void ApplyFilter_FilterByKeyAndNameThatDoesNotMatchAnyItems_NoItemsReturned()
    {
        // arrange
        var expected = new List<EntityType>();
        var items = GetItems();
        var filter = new EntityTypesFilter { Key = ItemKey2NameB.Key, Name = ItemKey3NameC.Name }; // each individually matches an item, but none when combined

        // act
        var result = QueryableExtensions.ApplyFilter(source: items.AsQueryable(), filter: filter).ToList();

        // assert
        result.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public void ApplyFilter_FilterByIds_MatchingItemsReturned()
    {
        var filter = new EntityTypesFilter { Id = [ItemKey2NameB.Id, ItemKey4NameA.Id, 99.ToGuid()] };
        QueryableExtensions.ApplyFilter(source: GetItems().AsQueryable(), filter: filter).Select(x => x.Key).Should().BeEquivalentTo("key2", "key4");
    }

    [Theory]
    [InlineData("rol", "Role", "RolePermission", "UserRole")]
    [InlineData("PERMISSION", "RolePermission")]
    [InlineData("nothing")]
    public void ApplyFilter_FilterByPartOfName_MatchingItemsReturnedIgnoringCapitals(string text, params string[] expected)
    {
        TestItem[] items = [NewItem(1, "Role"), NewItem(2, "RolePermission"), NewItem(3, "User"), NewItem(4, "UserRole")];
        QueryableExtensions.ApplyFilter(source: items.AsQueryable(), filter: new EntityTypesFilter { NameContains = text }).Select(x => x.Name).Should().Equal(expected);

        static TestItem NewItem(int id, string name) => new() { Id = id.ToGuid(), Key = $"key{id}", Name = name };
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(EntityTypesOrderingProperty.Id, true)]
    [InlineData(EntityTypesOrderingProperty.Id, false)]
    [InlineData(EntityTypesOrderingProperty.Key, true)]
    [InlineData(EntityTypesOrderingProperty.Key, false)]
    [InlineData(EntityTypesOrderingProperty.Name, true)]
    [InlineData(EntityTypesOrderingProperty.Name, false)]
    public void OrderBy_SpecifiedOrderingMethod_OrdersItemsAsExpected(EntityTypesOrderingProperty? property, bool? ascending)
    {
        // arrange
        var expected = GetItemsOrdered(property: property, ascending: ascending).ToList();
        var items = GetItems();
        OrderingMethod<EntityTypesOrderingProperty> orderingMethod;
        if (property.HasValue && ascending.HasValue)
        {
            orderingMethod = new OrderingMethod<EntityTypesOrderingProperty>
            {
                OrderBy = [new OrderBy<EntityTypesOrderingProperty> { Ascending = ascending.Value, Property = property.Value }],
            };
        }
        else
        {
            orderingMethod = OrderingMethod<EntityTypesOrderingProperty>.Default;
        }

        // act
        var result = QueryableExtensions.OrderBy(source: items.AsQueryable(), orderingMethod: orderingMethod).ToList();

        // assert
        result.Should().BeEquivalentTo(expected, opt => opt.WithStrictOrdering());
    }

    [Fact]
    public void SelectToModel_SpecifiedSingleItemQuery_ExpectedModelQueryReturned()
    {
        // arrange
        var expectedItem = ItemKey3NameC;
        var expected = new List<EntityTypeModel> { new() { Id = expectedItem.Id, Key = expectedItem.Key, Name = expectedItem.Name } };
        var source = GetItems().AsQueryable().Where(x => x.Key == expectedItem.Key);

        // act
        var result = QueryableExtensions.SelectToModel(source: source).ToList();

        // assert
        result.Should().BeEquivalentTo(expected);
    }

    // purposely constructed so that ordering by each property is different
    private static TestItem ItemKey1NameE => new() { Id = 4.ToGuid(), Key = "key1", Name = "E" };
    private static TestItem ItemKey2NameB => new() { Id = 1.ToGuid(), Key = "key2", Name = "B" };
    private static TestItem ItemKey3NameC => new() { Id = 5.ToGuid(), Key = "key3", Name = "C" };
    private static TestItem ItemKey4NameA => new() { Id = 2.ToGuid(), Key = "key4", Name = "A" };
    private static TestItem ItemKey5NameD => new() { Id = 3.ToGuid(), Key = "key5", Name = "D" };

    private static IEnumerable<TestItem> GetItems()
    {
        // in no particular order
        yield return ItemKey1NameE;
        yield return ItemKey4NameA;
        yield return ItemKey2NameB;
        yield return ItemKey5NameD;
        yield return ItemKey3NameC;
    }

    private static IEnumerable<TestItem> GetItemsOrdered(EntityTypesOrderingProperty? property, bool? ascending)
    {
        switch ((property, ascending))
        {
            case (EntityTypesOrderingProperty.Id, false):
                yield return ItemKey3NameC;
                yield return ItemKey1NameE;
                yield return ItemKey5NameD;
                yield return ItemKey4NameA;
                yield return ItemKey2NameB;
                break;
            case (EntityTypesOrderingProperty.Id, _):
                yield return ItemKey2NameB;
                yield return ItemKey4NameA;
                yield return ItemKey5NameD;
                yield return ItemKey1NameE;
                yield return ItemKey3NameC;
                break;
            case (EntityTypesOrderingProperty.Name, false):
                yield return ItemKey1NameE;
                yield return ItemKey5NameD;
                yield return ItemKey3NameC;
                yield return ItemKey2NameB;
                yield return ItemKey4NameA;
                break;
            case (EntityTypesOrderingProperty.Name, _):
                yield return ItemKey4NameA;
                yield return ItemKey2NameB;
                yield return ItemKey3NameC;
                yield return ItemKey5NameD;
                yield return ItemKey1NameE;
                break;
            case (EntityTypesOrderingProperty.Key, false):
                yield return ItemKey5NameD;
                yield return ItemKey4NameA;
                yield return ItemKey3NameC;
                yield return ItemKey2NameB;
                yield return ItemKey1NameE;
                break;
            case (EntityTypesOrderingProperty.Key, _):
                yield return ItemKey1NameE;
                yield return ItemKey2NameB;
                yield return ItemKey3NameC;
                yield return ItemKey4NameA;
                yield return ItemKey5NameD;
                break;
            default: // default ordering method is name ascending
                yield return ItemKey4NameA;
                yield return ItemKey2NameB;
                yield return ItemKey3NameC;
                yield return ItemKey5NameD;
                yield return ItemKey1NameE;
                break;
        }
    }

    private class TestItem : IReadOnlyEntityType, IReadOnlyGuidId
    {
        public Guid Id { get; init; }
        public required string Key { get; init; }
        public required string Name { get; init; }
    }
}
