using AwesomeAssertions;
using Desic.Application.Users;
using Desic.Application.Users.List;
using Desic.Domain.Users;

namespace Desic.Application.Tests.Unit.Users.List;

public class ListUsersRequestValidatorTests
{
    private readonly ListUsersRequestValidator _validator = new();

    [Theory]
    [InlineData(null)]
    [InlineData(User.MaxLengthUsername)]
    public void Validate_UsernameContainsWithinLimit_Valid(int? length) => _validator.Validate(Request(length)).IsValid.Should().BeTrue();

    [Fact]
    public void Validate_UsernameContainsOneTooLong_InvalidWithErrorKeyedByQueryParameter()
        => _validator.Validate(Request(User.MaxLengthUsername + 1)).Errors.Should().ContainSingle().Which.PropertyName.Should().Be(nameof(UsersFilter.UsernameContains));

    private static ListUsersRequest Request(int? length) => new() { CurrentUser = TestCallers.Nobody, Filter = new UsersFilter { UsernameContains = length is { } x ? new string('a', x) : null } };
}
