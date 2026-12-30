using AwesomeAssertions;
using Desic.Application.Users.Register;
using Desic.Application.Users.SuggestUsername;

namespace Desic.Application.Tests.Unit.Users.SuggestUsername;

public class UsernameSuggestionTests
{
    [Theory]
    [InlineData("jane.doe", "jane.doe")]
    [InlineData("Jane.Doe@example.com", "jane.doe")]
    [InlineData("jane.doe+desic@example.com", "jane.doe")]
    [InlineData("jane.doe@example.com+x", "jane.doe")]
    [InlineData("José Núñez", "jose.nunez")]
    [InlineData("Seán O'Brien", "sean.obrien")]
    [InlineData("Jane van der Berg", "jane.van.der.berg")]
    [InlineData("İpek Yilmaz", "ipek.yilmaz")] // a capital with a dot, which isn't the i of every language
    [InlineData("Anne-Marie_Smith2", "anne-marie_smith2")]
    [InlineData(" -Jane.  -Doe_. ", "jane.doe")] // one separator, the first, and none at the start or end
    [InlineData("jane.'.doe", "jane.doe")] // what is left out doesn't separate the two
    [InlineData("jane\u00A0doe\t2\n", "jane.doe.2")] // other spaces
    [InlineData("jane\u200B.doe\0", "jane.doe")] // characters that nobody sees
    [InlineData(@"CONTOSO\jane", "contosojane")]
    [InlineData("a1234", "a1234")]
    [InlineData("""{"name":"jane"}""", "namejane")] // a claim that is an object
    public void Create_UsableValue_Username(string value, string expected) => UsernameSuggestion.Create(value).Should().Be(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("@example.com")]
    [InlineData("jane")] // too short
    [InlineData("jane@example.com")]
    [InlineData("j.a'n'")] // too short without the apostrophes
    [InlineData("0612345678")] // no letter
    [InlineData("+31612345678")]
    [InlineData("12-34_56.78")]
    [InlineData("....._____-----")]
    [InlineData("jane_contoso.com#EXT#@tenant.onmicrosoft.com")]
    [InlineData("jane_contoso.com_EXT_@tenant.onmicrosoft.com")]
    [InlineData("jane_contoso.com_ext_@tenant.onmicrosoft.com")]
    [InlineData("jane.doe#")]
    [InlineData("Søren Kierkegaard")]
    [InlineData("Łukasz Nowak")]
    [InlineData("Jürgen Groß")]
    [InlineData("山田 太郎")]
    [InlineData("한국어 jane.doe")] // becomes separate letters when the accents are removed
    [InlineData("jane.doe٣")] // a digit of another script
    [InlineData("jane.doe 😀")]
    [InlineData("jane.doe ❤")] // an emoji that isn't a surrogate pair
    public void Create_ValueThatCanNotBeUsed_Null(string? value) => UsernameSuggestion.Create(value).Should().BeNull();

    [Theory]
    [InlineData(100, true)]
    [InlineData(101, false)]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public void Create_LengthOfResult_OnlyWhatAUsernameCanHave(int length, bool isUsable)
    {
        var name = new string('a', length);
        UsernameSuggestion.Create(name).Should().Be(isUsable ? name : null);
    }

    [Theory]
    [InlineData(256, "jane.doe")]
    [InlineData(257, null)]
    public void Create_LengthOfValue_AtMost256Characters(int length, string? expected) => UsernameSuggestion.Create("jane.doe@".PadRight(length, 'x')).Should().Be(expected);

    // not in the InlineData as text, because an attribute can't have half of a surrogate pair
    [Theory]
    [InlineData(0xFFFE)]
    [InlineData(0xD800)] // half of a surrogate pair
    [InlineData(0xDC00)] // the other half
    public void Create_InvalidUnicode_NullWithoutThrowing(int character)
    {
        var act = () => UsernameSuggestion.Create($"jane.doe{(char)character}");
        act.Should().NotThrow().Which.Should().BeNull();
    }

    [Fact]
    public void Create_AnyText_NothingOrUsernameThatCanBeRegistered()
    {
        // arrange
        var validator = new RegisterUserValidator();
        var random = new Random(1); // the same texts every time
        var count = 0;

        // act and assert
        for (var i = 0; i < 20_000; i++)
        {
            // mostly characters that a name can have, now and then any other one
            var value = string.Concat(Enumerable.Range(0, random.Next(1, 300)).Select(_ => random.Next(400) == 0 ? (char)random.Next(0x10000) : "abcdeXYZ019éñ._- '"[random.Next(18)]));
            if (UsernameSuggestion.Create(value) is not { } username) continue;
            count++;
            validator.Validate(new RegisterUser { Username = username }).IsValid.Should().BeTrue(because: username);
        }

        count.Should().BeGreaterThan(1_000); // otherwise this proves nothing
    }
}
