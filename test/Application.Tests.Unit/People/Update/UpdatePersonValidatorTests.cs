using AwesomeAssertions;
using Desic.Application.People.Update;
using FluentValidation.TestHelper;

namespace Desic.Application.Tests.Unit.People.Update;

public class UpdatePersonValidatorTests
{
    private readonly UpdatePersonValidator _validator = new();

    [Fact]
    public void Validate_OnlyDisplayName_NoValidationErrors() => _validator.TestValidate(new UpdatePerson { DisplayName = "Ann" }).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_DisplayNameMissing_OnlyThatItIsEmptyIsReported(string? value)
    {
        var result = _validator.TestValidate(new UpdatePerson { DisplayName = value!, GivenName = "Ann" });

        result.ShouldHaveValidationErrorFor(x => x.DisplayName).WithErrorCode("NotEmptyValidator").Only();
    }

    [Theory]
    [InlineData(nameof(UpdatePerson.DisplayName), "Ann Smith")]
    [InlineData(nameof(UpdatePerson.GivenName), "Zoë Ångström")] // non-ASCII
    [InlineData(nameof(UpdatePerson.FamilyName), "é")] // combining mark
    [InlineData(nameof(UpdatePerson.Locale), "zh-Hant-TW")]
    [InlineData(nameof(UpdatePerson.TimeZone), "America/Argentina/Buenos_Aires")]
    public void Validate_ValidValue_NoValidationErrors(string property, string value) => _validator.TestValidate(With(property, value)).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData(nameof(UpdatePerson.DisplayName), 200)]
    [InlineData(nameof(UpdatePerson.GivenName), 100)]
    [InlineData(nameof(UpdatePerson.FamilyName), 100)]
    [InlineData(nameof(UpdatePerson.TimeZone), 64)]
    public void Validate_MaximumLength_NoValidationErrorsAndOneMoreIsRejected(string property, int maxLength)
    {
        _validator.TestValidate(With(property, new string('a', maxLength))).ShouldNotHaveAnyValidationErrors();
        _validator.TestValidate(With(property, new string('a', maxLength + 1))).ShouldHaveValidationErrorFor(property);
    }

    [Fact]
    public void Validate_LocaleOfMaximumLength_NoValidationErrorsAndOneMoreIsRejected()
    {
        _validator.TestValidate(With(nameof(UpdatePerson.Locale), "aa-aaaaaaaa-aaaaaaaa-aaaaaaaa-aaaaa")).ShouldNotHaveAnyValidationErrors(); // 35
        _validator.TestValidate(With(nameof(UpdatePerson.Locale), "aa-aaaaaaaa-aaaaaaaa-aaaaaaaa-aaaaaa")).ShouldHaveValidationErrorFor(nameof(UpdatePerson.Locale)); // 36
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" Ann")] // leading space
    [InlineData("Ann ")]
    [InlineData("Ann\nSmith")] // line break
    [InlineData("Ann\n")]
    [InlineData("Ann\u202ESmith")] // right-to-left override
    public void Validate_InvalidName_ValidationErrorKeyedByProperty(string value)
    {
        _validator.TestValidate(With(nameof(UpdatePerson.DisplayName), value)).ShouldHaveValidationErrorFor(nameof(UpdatePerson.DisplayName));
        _validator.TestValidate(With(nameof(UpdatePerson.GivenName), value)).ShouldHaveValidationErrorFor(nameof(UpdatePerson.GivenName));
        _validator.TestValidate(With(nameof(UpdatePerson.FamilyName), value)).ShouldHaveValidationErrorFor(nameof(UpdatePerson.FamilyName));
    }

    [Theory]
    [InlineData(nameof(UpdatePerson.Locale), "")]
    [InlineData(nameof(UpdatePerson.Locale), "en_US")]
    [InlineData(nameof(UpdatePerson.Locale), "en-US\n")]
    [InlineData(nameof(UpdatePerson.TimeZone), "")]
    [InlineData(nameof(UpdatePerson.TimeZone), "Europe//Amsterdam")]
    [InlineData(nameof(UpdatePerson.TimeZone), "Europe/Amsterdam\n")]
    public void Validate_InvalidLocaleOrTimeZone_ValidationErrorKeyedByProperty(string property, string value) => _validator.TestValidate(With(property, value)).ShouldHaveValidationErrorFor(property);
    // only the length is reported, so the text is never matched against the pattern
    [Theory]
    [InlineData(nameof(UpdatePerson.DisplayName))]
    [InlineData(nameof(UpdatePerson.GivenName))]
    [InlineData(nameof(UpdatePerson.FamilyName))]
    [InlineData(nameof(UpdatePerson.Locale))]
    [InlineData(nameof(UpdatePerson.TimeZone))]
    public void Validate_VeryLongInvalidValue_OnlyTheLengthIsReported(string property)
    {
        var result = _validator.TestValidate(With(property, new string('a', 100_000) + " "));

        result.Errors.Should().ContainSingle().Which.ErrorCode.Should().Be("LengthValidator");
    }


    private static UpdatePerson With(string property, string value) => property switch
    {
        nameof(UpdatePerson.DisplayName) => new UpdatePerson { DisplayName = value },
        nameof(UpdatePerson.GivenName) => new UpdatePerson { DisplayName = "Ann", GivenName = value },
        nameof(UpdatePerson.FamilyName) => new UpdatePerson { DisplayName = "Ann", FamilyName = value },
        nameof(UpdatePerson.Locale) => new UpdatePerson { DisplayName = "Ann", Locale = value },
        nameof(UpdatePerson.TimeZone) => new UpdatePerson { DisplayName = "Ann", TimeZone = value },
        _ => throw new ArgumentOutOfRangeException(nameof(property)),
    };
}
