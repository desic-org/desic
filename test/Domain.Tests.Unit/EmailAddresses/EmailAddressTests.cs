using AwesomeAssertions;
using Desic.Domain.EmailAddresses;
using System.Text.RegularExpressions;

namespace Desic.Domain.Tests.Unit.EmailAddresses;

public class EmailAddressTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Theory]
    [InlineData(true, "a@b")]
    [InlineData(true, "ann.smith+tag@example.com")]
    [InlineData(true, "zoë@ångström.example")]
    [InlineData(false, "a@b@c")]
    [InlineData(false, "a\0@b")]
    [InlineData(false, " a@b")]
    [InlineData(false, "a@b\n")]
    [InlineData(false, "a\u202E@b")]
    [InlineData(false, "a@b\u200B")]
    [InlineData(false, "a b@c")]
    [InlineData(false, "@b")]
    [InlineData(false, "a@")]
    [InlineData(false, "ab")]
    public void RegexAddress_Value_ExpectedResult(bool expected, string value)
    {
        Regex.IsMatch(value, EmailAddress.RegexAddress, RegexOptions.None, Timeout).Should().Be(expected);
    }

    [Fact]
    public void RegexAddress_VeryLongInvalidInput_RejectedFast()
    {
        var value = "a@" + new string('b', 100_000) + "@";

        Regex.IsMatch(value, EmailAddress.RegexAddress, RegexOptions.None, Timeout).Should().BeFalse(); // a RegexMatchTimeoutException would fail the test
    }

    [Fact]
    public void MaxLengthAddress_ExpectedValue()
    {
        EmailAddress.MaxLengthAddress.Should().Be(254);
    }
}
