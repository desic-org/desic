using Desic.Application.SystemStatuses.Update;
using Desic.Application.Users.Current;
using Desic.Domain.SystemStatuses;
using FluentValidation.TestHelper;

namespace Desic.Application.Tests.Unit.SystemStatuses;

public class UpdateSystemStatusRequestValidatorTests
{
    private readonly UpdateSystemStatusRequestValidator _validator = new();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Back at 14:00 — è 日本 😀 <script>alert(1)</script> \"'\\")] // any text that is on one line
    public void Validate_MessageOnOneLine_NoValidationErrors(string? message)
    {
        foreach (var mode in Enum.GetValues<SystemMode>()) Validate(mode, message).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("two\nlines")]
    [InlineData("two\rlines")]
    [InlineData("ends with one\n")]
    [InlineData("a\tb")]
    [InlineData("a\0b")]
    [InlineData("a\u001Bb")] // starts a command in a terminal that shows the log
    [InlineData("a\u007Fb")]
    [InlineData("a\u0085b")]
    [InlineData("a\u2028b")]
    [InlineData("a\u2029b")]
    public void Validate_MessageWithControlCharacter_ValidationErrorKeyedByProperty(string message)
        => Validate(SystemMode.ReadOnly, message).ShouldHaveValidationErrorFor("Message").Only();

    [Fact]
    public void Validate_LengthOfMessage_OneTooLongIsRefused()
    {
        Validate(SystemMode.ReadOnly, new string('x', SystemStatus.MaxLengthMessage)).ShouldNotHaveAnyValidationErrors();
        Validate(SystemMode.ReadOnly, new string('x', SystemStatus.MaxLengthMessage + 1)).ShouldHaveValidationErrorFor("Message").Only();
    }

    // the api accepts the number of a value too
    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void Validate_NumberThatIsNoMode_ValidationErrorKeyedByProperty(int mode)
        => Validate((SystemMode)mode, null).ShouldHaveValidationErrorFor("Mode").Only();

    private TestValidationResult<UpdateSystemStatusRequest> Validate(SystemMode mode, string? message)
        => _validator.TestValidate(new UpdateSystemStatusRequest { CurrentUser = new CurrentUser(Id: Guid.CreateVersion7(), Username: "caller", Permissions: new HashSet<string>()), Model = new() { Mode = mode, Message = message } });
}
