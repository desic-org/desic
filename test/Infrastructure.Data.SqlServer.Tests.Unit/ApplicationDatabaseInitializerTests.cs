using AwesomeAssertions;

namespace Desic.Infrastructure.Data.SqlServer.Tests.Unit;

public class ApplicationDatabaseInitializerTests
{
    [Theory]
    [InlineData("api", "[api]")]
    [InlineData("a]b", "[a]]b]")]
    [InlineData("a]; DROP DATABASE [b", "[a]]; DROP DATABASE [b]")]
    [InlineData("]]", "[]]]]]")]
    [InlineData("it's", "[it's]")]
    public void Name_AnyValue_CannotEndTheName(string value, string expected) => ApplicationDatabaseInitializer.Name(value).Should().Be(expected);

    [Theory]
    [InlineData("password", "N'password'")]
    [InlineData("it's", "N'it''s'")]
    [InlineData("a'; DROP DATABASE b; --", "N'a''; DROP DATABASE b; --'")]
    [InlineData("''", "N''''''")]
    [InlineData("a]b", "N'a]b'")]
    public void Text_AnyValue_CannotEndTheText(string value, string expected) => ApplicationDatabaseInitializer.Text(value).Should().Be(expected);
}
