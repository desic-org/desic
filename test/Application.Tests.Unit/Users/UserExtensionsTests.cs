using AwesomeAssertions;
using Desic.Application.Users;
using Desic.Domain.Users;

namespace Desic.Application.Tests.Unit.Users;

public class UserExtensionsTests
{
    [Fact]
    public void ToModel_AllMappedPropertiesSpecified_AllPropertiesMapped()
    {
        // arrange
        var expected = new UserModel
        {
            IsActive = false,
            Username = "username-expected",
            Version = Guid.CreateVersion7(),
        };
        var source = new User
        {
            IsActive = expected.IsActive,
            Username = expected.Username,
            PersonId = Guid.CreateVersion7(),
            Version = expected.Version,
        };

        // act
        var result = UserExtensions.ToModel(source: source);

        // assert
        result.Should().BeEquivalentTo(expected);
    }
}
