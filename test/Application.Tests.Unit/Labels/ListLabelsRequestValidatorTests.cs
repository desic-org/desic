using AwesomeAssertions;
using Desic.Application.Labels;
using Desic.Application.Labels.List;
using Desic.Domain.Labels;

namespace Desic.Application.Tests.Unit.Labels;

public class ListLabelsRequestValidatorTests
{
    private readonly ListLabelsRequestValidator _validator = new();

    [Theory]
    [InlineData(null)]
    [InlineData(Label.MaxLengthName)]
    public void Validate_NameContainsWithinLimit_Valid(int? length) => _validator.Validate(Request(length)).IsValid.Should().BeTrue();

    [Fact]
    public void Validate_NameContainsOneTooLong_InvalidWithErrorKeyedByQueryParameter()
        => _validator.Validate(Request(Label.MaxLengthName + 1)).Errors.Should().ContainSingle().Which.PropertyName.Should().Be(nameof(LabelsFilter.NameContains));

    private static ListLabelsRequest Request(int? length) => new() { Filter = new LabelsFilter { NameContains = length is { } x ? new string('a', x) : null } };
}
