using AwesomeAssertions;
using Desic.Domain.PhoneNumbers;
using System.Text.RegularExpressions;

namespace Desic.Domain.Tests.Unit.PhoneNumbers;

public class PhoneNumberTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Theory]
    [InlineData(true, "+12")]
    [InlineData(true, "+31612345678")]
    [InlineData(true, "+123456789012345")] // 15 digits
    [InlineData(false, "+0123")]
    [InlineData(false, "+1")]
    [InlineData(false, "+1234567890123456")] // 16 digits
    [InlineData(false, "31612345678")]
    [InlineData(false, "+316 1234")]
    [InlineData(false, "+31612345678\n")]
    [InlineData(false, "")]
    public void RegexNumber_Value_ExpectedResult(bool expected, string value)
    {
        Regex.IsMatch(value, PhoneNumber.RegexNumber, RegexOptions.None, Timeout).Should().Be(expected);
    }

    [Fact]
    public void RegexNumber_VeryLongInvalidInput_RejectedFast()
    {
        var value = "+1" + new string('2', 100_000) + "x";

        Regex.IsMatch(value, PhoneNumber.RegexNumber, RegexOptions.None, Timeout).Should().BeFalse(); // a RegexMatchTimeoutException would fail the test
    }

    [Fact]
    public void MaxLengthNumber_FitsLongestValidNumber()
    {
        PhoneNumber.MaxLengthNumber.Should().Be(16); // "+" and 15 digits
    }
}
