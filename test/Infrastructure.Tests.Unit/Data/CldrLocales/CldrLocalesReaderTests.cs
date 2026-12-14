using AwesomeAssertions;
using Desic.Domain.People;
using Desic.Infrastructure.Data.CldrLocales;

namespace Desic.Infrastructure.Tests.Unit.Data.CldrLocales;

// reads the real embedded files
public class CldrLocalesReaderTests
{
    private const int ExpectedCount = 634;

    private readonly CldrLocalesReader _locales = new();

    [Fact]
    public void Tags_EmbeddedFiles_ExpectedCountOfOrderedUniqueTagsThatFit()
    {
        _locales.Tags.Should().HaveCount(ExpectedCount).And.OnlyHaveUniqueItems().And.BeInAscendingOrder(StringComparer.Ordinal);
        _locales.Tags.Should().AllSatisfy(x => x.Should().MatchRegex(Person.RegexLocale).And.Match(y => y.Length <= Person.MaxLengthLocale));
    }

    [Theory]
    [InlineData("nl-NL", true)]
    [InlineData("en-US", true)] // only in the file with the defaults
    [InlineData("de-DE", true)] // same
    [InlineData("zh-Hant-TW", true)] // a script and a region
    [InlineData("es-419", true)] // a region of digits
    [InlineData("nl", false)] // no region
    [InlineData("sr-Cyrl", false)] // only a script
    [InlineData("nl-nl", false)] // other capitals
    [InlineData("xx-XX", false)]
    public void Contains_Tag_OnlyExactTagsWithRegion(string tag, bool expected)
    {
        _locales.Contains(tag).Should().Be(expected);
        _locales.Tags.Contains(tag).Should().Be(expected);
    }
}
