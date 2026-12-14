using AwesomeAssertions;
using Desic.Application.People.UpdateContactDetails;
using FluentValidation.TestHelper;
using System.Diagnostics;

namespace Desic.Application.Tests.Unit.People.UpdateContactDetails;

public class UpdateContactDetailsItemValidatorTests
{
    private readonly UpdateEmailAddressValidator _emailValidator = new();
    private readonly UpdatePhoneNumberValidator _phoneValidator = new();

    [Theory]
    [InlineData("a@b")]
    [InlineData("Ann.Smith+tag@example.com")]
    [InlineData("\u00E9@\u00E9.test")] // non-ASCII
    public void ValidateEmail_ValidAddress_NoValidationErrors(string address) => _emailValidator.TestValidate(new UpdateEmailAddress { Address = address }).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void ValidateEmail_Length254Accepted255Rejected()
    {
        _emailValidator.TestValidate(new UpdateEmailAddress { Address = new string('a', 252) + "@b" }).ShouldNotHaveAnyValidationErrors();
        _emailValidator.TestValidate(new UpdateEmailAddress { Address = new string('a', 253) + "@b" }).ShouldHaveValidationErrorFor(x => x.Address);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a@b\n")]
    [InlineData(" a@b")]
    [InlineData("a@b ")]
    [InlineData("a\u202E@b")] // right-to-left override
    [InlineData("a@@b")]
    [InlineData("ab")]
    [InlineData("@b")]
    [InlineData("a@")]
    public void ValidateEmail_InvalidAddress_ValidationErrorKeyedByProperty(string address) => _emailValidator.TestValidate(new UpdateEmailAddress { Address = address }).ShouldHaveValidationErrorFor(x => x.Address);

    [Fact]
    public void ValidateEmail_AddressOf100000Characters_FailsFast()
    {
        var address = new string('a', 100_000);
        var stopwatch = Stopwatch.StartNew();

        var result = _emailValidator.TestValidate(new UpdateEmailAddress { Address = address });

        result.ShouldHaveValidationErrorFor(x => x.Address);
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
    }

    [Theory]
    [InlineData("+15550100001")]
    [InlineData("+12")] // the shortest
    [InlineData("+123456789012345")] // 15 digits, the maximum
    public void ValidatePhone_ValidNumber_NoValidationErrors(string number) => _phoneValidator.TestValidate(new UpdatePhoneNumber { Number = number }).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void ValidatePhone_PlusOneAnd14DigitsAcceptedAnd15Rejected()
    {
        _phoneValidator.TestValidate(new UpdatePhoneNumber { Number = "+1" + new string('2', 14) }).ShouldNotHaveAnyValidationErrors();
        _phoneValidator.TestValidate(new UpdatePhoneNumber { Number = "+1" + new string('2', 15) }).ShouldHaveValidationErrorFor(x => x.Number);
    }

    [Theory]
    [InlineData("")]
    [InlineData("+0123")]
    [InlineData("1234")]
    [InlineData("+1234\n")]
    [InlineData("+1 234")]
    [InlineData("+")]
    [InlineData("+1")] // a single digit
    public void ValidatePhone_InvalidNumber_ValidationErrorKeyedByProperty(string number) => _phoneValidator.TestValidate(new UpdatePhoneNumber { Number = number }).ShouldHaveValidationErrorFor(x => x.Number);

    [Theory]
    [InlineData("020 7946 0958")]
    [InlineData("+44 20 7946 0958")]
    [InlineData("+44 (0)20 7946 0958")] // longer than a number can be
    public void ValidatePhone_OtherNotation_ErrorSaysTheFormat(string number)
        => _phoneValidator.TestValidate(new UpdatePhoneNumber { Number = number }).ShouldHaveValidationErrorFor(x => x.Number)
            .WithErrorMessage("A phone number must start with + and the country code, followed by only digits (15 at most), e.g. +442079460958").Only();
}
