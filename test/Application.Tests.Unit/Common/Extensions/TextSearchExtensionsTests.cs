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

    [Theory]
    [InlineData("support", "Support", 1)]
    [InlineData("SUPPORT", "support", 1)]
    [InlineData("support", "Support managers", 2)]
    [InlineData("support", "Supporters support", 2)]
    [InlineData("SUPPORT", "Customer support", 3)]
    [InlineData("support", "Customer supporters", 3)]
    [InlineData("support billing", "The support billing", 3)]
    [InlineData("support", "Help/Support", 4)] // no space before it
    [InlineData("port", "Support", 4)]
    [InlineData("other", "Support", 4)]
    [InlineData("équipe", "Équipe", 1)]
    [InlineData("ÉQUIPE", "équipe b", 2)]
    [InlineData("équipe", "Une Équipe", 3)]
    [InlineData("équipe", "Superéquipe", 4)]
    public void GetMatchGroup_Text_ExpectedGroup(string text, string name, int expected)
        => TextSearchExtensions.GetMatchGroup<Item>(text, x => x.Name!).Compile()(new Item(1, name, null)).Should().Be(expected);
}
