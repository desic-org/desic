using AwesomeAssertions;
using Desic.Application.People.IdentityProvider;
using Desic.Application.Users.SuggestUsername;

namespace Desic.Application.Tests.Unit.Users.SuggestUsername;

public class SuggestUsernameRequestHandlerTests
{
    [Theory]
    [InlineData("the.login", "the.email@example.com", "Given", "Family", "the.login")]
    [InlineData(null, "the.email@example.com", "Given", "Family", "the.email")]
    [InlineData("jane", "the.email@example.com", "Given", "Family", "the.email")] // the first one is too short
    [InlineData("jane_contoso.com#EXT#@tenant.onmicrosoft.com", "jane@contoso.com", "Jane", "Doe", "jane.doe")]
    [InlineData("+31612345678", null, "Jane", "Doe", "jane.doe")]
    [InlineData(null, null, "Jane", "van der Berg", "jane.van.der.berg")]
    [InlineData(null, null, "Josephine", null, "josephine")] // only one of the two names
    [InlineData(null, null, null, "O'Brien", "obrien")]
    [InlineData("jane", "jane@example.com", "Søren", "Kierkegaard", null)]
    [InlineData(null, null, null, null, null)]
    public async Task Handle_ValuesOfToken_FirstUsableOne(string? preferredUsername, string? emailAddress, string? givenName, string? familyName, string? expected)
    {
        // arrange
        var request = new SuggestUsernameRequest { PreferredUsername = preferredUsername, Profile = NewProfile(emailAddress, givenName, familyName) };

        // act
        var result = await new SuggestUsernameRequestHandler().Handle(request, TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Username.Should().Be(expected);
    }

    // the LoggingBehavior logs the request
    [Fact]
    public void ToString_Request_NoValues()
    {
        var result = new SuggestUsernameRequest { PreferredUsername = "the.login", Profile = NewProfile("the.email@example.com", null, null) }.ToString();

        result.Should().Contain("PreferredUsername = set").And.Contain("EmailAddress: set");
        result.Should().NotContain("the.login").And.NotContain("the.email");
        new SuggestUsernameRequest().ToString().Should().Contain("PreferredUsername = not set");
    }

    private static IdentityProviderProfile NewProfile(string? emailAddress, string? givenName, string? familyName)
        => IdentityProviderProfile.Create(null, givenName, familyName, null, null, emailAddress, false, null, false, null);
}
