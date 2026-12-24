using AwesomeAssertions;
using Desic.Application.Roles;
using Desic.Application.Roles.List;
using Desic.Domain.Roles;

namespace Desic.Application.Tests.Unit.Roles;

public class ListRolesRequestValidatorTests
{
    private readonly ListRolesRequestValidator _validator = new();

    [Theory]
    [InlineData(null)]
    [InlineData(Role.MaxLengthName)]
    public void Validate_NameContainsWithinLimit_Valid(int? length) => _validator.Validate(Request(length)).IsValid.Should().BeTrue();

    [Fact]
    public void Validate_NameContainsOneTooLong_InvalidWithErrorKeyedByQueryParameter()
        => _validator.Validate(Request(Role.MaxLengthName + 1)).Errors.Should().ContainSingle().Which.PropertyName.Should().Be(nameof(RolesFilter.NameContains));

    private static ListRolesRequest Request(int? length) => new() { CurrentUser = TestCallers.Nobody, Filter = new RolesFilter { NameContains = length is { } x ? new string('a', x) : null } };
}
