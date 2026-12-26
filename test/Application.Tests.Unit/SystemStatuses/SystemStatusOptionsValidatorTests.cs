using AwesomeAssertions;
using Desic.Application.SystemStatuses;
using Desic.Domain.SystemStatuses;

namespace Desic.Application.Tests.Unit.SystemStatuses;

public class SystemStatusOptionsValidatorTests
{
    [Theory]
    [InlineData(SystemMode.Normal, null)]
    [InlineData(SystemMode.ReadOnly, "")]
    [InlineData(SystemMode.Down, "Zurück um 14:00 – 日本 😀 <b>'\"")]
    public void Validate_ValidValues_Succeeds(SystemMode mode, string? message)
        => Validate(mode, message).Should().BeEmpty();

    [Fact]
    public void Validate_LengthOfMessage_OneTooLongIsRefused()
    {
        Validate(SystemMode.Down, new string('a', SystemStatus.MaxLengthMessage)).Should().BeEmpty();
        Validate(SystemMode.Down, new string('a', SystemStatus.MaxLengthMessage + 1)).Should().ContainSingle().Which.Should().StartWith("SystemStatus:Message ");
    }

    [Theory]
    [InlineData((SystemMode)3)] // the configuration binder accepts any number
    [InlineData((SystemMode)(-1))]
    public void Validate_NumberThatIsNoMode_Fails(SystemMode mode)
        => Validate(mode, null).Should().ContainSingle().Which.Should().Be("SystemStatus:Mode has to be one of Normal, ReadOnly, Down");

    [Theory]
    [InlineData("a\nb")]
    [InlineData("ends with one\n")]
    [InlineData("a\rb")]
    [InlineData("a\tb")]
    [InlineData("a\0b")]
    [InlineData("a\u001Bb")] // starts a color in a terminal
    [InlineData("a\u007Fb")]
    [InlineData("a\u0085b")]
    [InlineData("a\u2028b")]
    [InlineData("a\u2029b")]
    public void Validate_MessageWithControlCharacter_Fails(string message)
        => Validate(SystemMode.Down, message).Should().ContainSingle().Which.Should().StartWith("SystemStatus:Message ");

    private static IEnumerable<string> Validate(SystemMode mode, string? message)
        => new SystemStatusOptionsValidator().Validate(name: null, new SystemStatusOptions { Mode = mode, Message = message }).Failures ?? [];
}
