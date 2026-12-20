using AwesomeAssertions;
using Desic.Application.Common.Extensions;

namespace Desic.Application.Tests.Unit.Common.Extensions;

// the integration tests of the lists verify what the databases do with it
public class TextSearchExtensionsTests
{
    private sealed record Item(int Id, string? Name, string? Description);

    private static readonly Item[] _items = [new(1, "Alice", null), new(2, null, "Knows Alice"), new(3, "Bob", "Åland"), new(4, null, null)];

    [Theory]
    [InlineData("alice", new[] { 1, 2 })]
    [InlineData("LIC", new[] { 1, 2 })]
    [InlineData("bob", new[] { 3 })]
    [InlineData("ÅLAND", new[] { 3 })]
    [InlineData("carol", new int[0])]
    public void WhereContains_TwoProperties_ItemsWithTheTextInOneOfThem(string text, int[] expectedIds)
        => _items.AsQueryable().WhereContains(text, x => x.Name, x => x.Description).Select(x => x.Id).Should().Equal(expectedIds);

    [Fact]
    public void WhereContains_OneProperty_OtherPropertyNotSearched()
        => _items.AsQueryable().WhereContains("alice", x => x.Name).Select(x => x.Id).Should().Equal(1);
}
