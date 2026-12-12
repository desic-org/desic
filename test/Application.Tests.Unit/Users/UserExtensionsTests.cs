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
            PersonId = Guid.CreateVersion7(),
            DisplayName = "Display Name",
            Username = "username-expected",
            Version = Guid.CreateVersion7(),
        };
        var source = new User
        {
            IsActive = expected.IsActive,
            Username = expected.Username,
            PersonId = expected.PersonId,
            Version = expected.Version,
        };

        // act
        var result = UserExtensions.ToModel(source: source, displayName: expected.DisplayName);

        // assert
        result.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public void ToModel_PersonWithoutDisplayName_DisplayNameNull()
    {
        var source = new User { PersonId = Guid.CreateVersion7(), Username = "username" };

        UserExtensions.ToModel(source: source, displayName: null).DisplayName.Should().BeNull();
    }
}
