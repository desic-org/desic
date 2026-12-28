using AwesomeAssertions;
using Desic.Application.Processes;
using Desic.Application.Processes.List;
using Desic.Domain.Processes;

namespace Desic.Application.Tests.Unit.Processes;

public class ListProcessesRequestValidatorTests
{
    private readonly ListProcessesRequestValidator _validator = new();

    [Theory]
    [InlineData(null)]
    [InlineData(Process.MaxLengthName)]
    public void Validate_NameContainsWithinLimit_Valid(int? length) => _validator.Validate(Request(length)).IsValid.Should().BeTrue();

    [Fact]
    public void Validate_NameContainsOneTooLong_InvalidWithErrorKeyedByQueryParameter()
        => _validator.Validate(Request(Process.MaxLengthName + 1)).Errors.Should().ContainSingle().Which.PropertyName.Should().Be(nameof(ProcessesFilter.NameContains));

    private static ListProcessesRequest Request(int? length) => new() { Filter = new ProcessesFilter { NameContains = length is { } x ? new string('a', x) : null } };
}
