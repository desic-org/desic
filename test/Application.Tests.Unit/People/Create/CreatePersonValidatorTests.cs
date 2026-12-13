using Desic.Application.People.Create;
using FluentValidation.TestHelper;

namespace Desic.Application.Tests.Unit.People.Create;

public class CreatePersonValidatorTests
{
    private readonly CreatePersonValidator _validator = new();

    [Fact]
    public void Validate_OnlyDisplayName_NoValidationErrors() => _validator.TestValidate(new CreatePerson { DisplayName = "Ann" }).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_DisplayNameMissing_OnlyThatItIsEmptyIsReported(string? value)
    {
        var result = _validator.TestValidate(new CreatePerson { DisplayName = value!, GivenName = "Ann" });

        result.ShouldHaveValidationErrorFor(x => x.DisplayName).WithErrorCode("NotEmptyValidator").Only();
    }

    [Theory]
    [InlineData(nameof(CreatePerson.DisplayName), "Ann Smith")]
    [InlineData(nameof(CreatePerson.GivenName), "Zoë Ångström")] // non-ASCII
    [InlineData(nameof(CreatePerson.FamilyName), "é")] // combining mark
    [InlineData(nameof(CreatePerson.Locale), "zh-Hant-TW")]
    [InlineData(nameof(CreatePerson.TimeZone), "America/Argentina/Buenos_Aires")]
    public void Validate_ValidValue_NoValidationErrors(string property, string value) => _validator.TestValidate(With(property, value)).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData(nameof(CreatePerson.DisplayName), 200)]
    [InlineData(nameof(CreatePerson.GivenName), 100)]
    [InlineData(nameof(CreatePerson.FamilyName), 100)]
    [InlineData(nameof(CreatePerson.TimeZone), 64)]
    public void Validate_MaximumLength_NoValidationErrorsAndOneMoreIsRejected(string property, int maxLength)
    {
        _validator.TestValidate(With(property, new string('a', maxLength))).ShouldNotHaveAnyValidationErrors();
        _validator.TestValidate(With(property, new string('a', maxLength + 1))).ShouldHaveValidationErrorFor(property);
    }

    [Fact]
    public void Validate_LocaleOfMaximumLength_NoValidationErrorsAndOneMoreIsRejected()
    {
        _validator.TestValidate(With(nameof(CreatePerson.Locale), "aa-aaaaaaaa-aaaaaaaa-aaaaaaaa-aaaaa")).ShouldNotHaveAnyValidationErrors(); // 35
        _validator.TestValidate(With(nameof(CreatePerson.Locale), "aa-aaaaaaaa-aaaaaaaa-aaaaaaaa-aaaaaa")).ShouldHaveValidationErrorFor(nameof(CreatePerson.Locale)); // 36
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
        _validator.TestValidate(With(nameof(CreatePerson.DisplayName), value)).ShouldHaveValidationErrorFor(nameof(CreatePerson.DisplayName));
        _validator.TestValidate(With(nameof(CreatePerson.GivenName), value)).ShouldHaveValidationErrorFor(nameof(CreatePerson.GivenName));
        _validator.TestValidate(With(nameof(CreatePerson.FamilyName), value)).ShouldHaveValidationErrorFor(nameof(CreatePerson.FamilyName));
    }

    [Theory]
    [InlineData(nameof(CreatePerson.Locale), "")]
    [InlineData(nameof(CreatePerson.Locale), "en_US")]
    [InlineData(nameof(CreatePerson.Locale), "en-US\n")]
    [InlineData(nameof(CreatePerson.TimeZone), "")]
    [InlineData(nameof(CreatePerson.TimeZone), "Europe//Amsterdam")]
    [InlineData(nameof(CreatePerson.TimeZone), "Europe/Amsterdam\n")]
    public void Validate_InvalidLocaleOrTimeZone_ValidationErrorKeyedByProperty(string property, string value) => _validator.TestValidate(With(property, value)).ShouldHaveValidationErrorFor(property);

    private static CreatePerson With(string property, string value) => property switch
    {
        nameof(CreatePerson.DisplayName) => new CreatePerson { DisplayName = value },
        nameof(CreatePerson.GivenName) => new CreatePerson { DisplayName = "Ann", GivenName = value },
        nameof(CreatePerson.FamilyName) => new CreatePerson { DisplayName = "Ann", FamilyName = value },
        nameof(CreatePerson.Locale) => new CreatePerson { DisplayName = "Ann", Locale = value },
        nameof(CreatePerson.TimeZone) => new CreatePerson { DisplayName = "Ann", TimeZone = value },
        _ => throw new ArgumentOutOfRangeException(nameof(property)),
    };
}
