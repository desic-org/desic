using AwesomeAssertions;
using Desic.Application.People.UpdateContactDetails;
using FluentValidation.TestHelper;
using System.Diagnostics;

namespace Desic.Application.Tests.Unit.People.UpdateContactDetails;

// the namespace has the name of the type
using UpdateContactDetails = Desic.Application.People.UpdateContactDetails.UpdateContactDetails;

public class UpdateContactDetailsValidatorTests
{
    private readonly UpdateContactDetailsValidator _validator = new();

    [Fact]
    public void Validate_BothListsEmpty_NoValidationErrors() => _validator.TestValidate(new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [] }).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_TenItemsOfEach_NoValidationErrorsAndElevenAreRejected()
    {
        _validator.TestValidate(Details(Emails(10), Phones(10))).ShouldNotHaveAnyValidationErrors();

        var result = _validator.TestValidate(Details(Emails(11), Phones(11)));

        result.ShouldHaveValidationErrorFor(nameof(UpdateContactDetails.EmailAddresses));
        result.ShouldHaveValidationErrorFor(nameof(UpdateContactDetails.PhoneNumbers));
    }

    [Fact]
    public void Validate_EmailsOnlyDifferingInCase_ValidationErrorKeyedByList()
    {
        var result = _validator.TestValidate(Details([new UpdateEmailAddress { Address = "a@x.test", IsPrimary = true }, new UpdateEmailAddress { Address = "A@X.test" }], []));

        result.ShouldHaveValidationErrorFor(nameof(UpdateContactDetails.EmailAddresses));
        result.ShouldNotHaveValidationErrorFor(nameof(UpdateContactDetails.PhoneNumbers));
    }

    [Fact]
    public void Validate_SamePhoneTwice_ValidationErrorKeyedByList()
        => _validator.TestValidate(Details([], [new UpdatePhoneNumber { Number = "+15550100001", IsPrimary = true }, new UpdatePhoneNumber { Number = "+15550100001" }])).ShouldHaveValidationErrorFor(nameof(UpdateContactDetails.PhoneNumbers));

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    public void Validate_PrimaryCountOtherThanOne_ValidationErrorForEachList(int primaryCount)
    {
        var result = _validator.TestValidate(Details(Emails(3, primaryCount), Phones(3, primaryCount)));

        result.ShouldHaveValidationErrorFor(nameof(UpdateContactDetails.EmailAddresses));
        result.ShouldHaveValidationErrorFor(nameof(UpdateContactDetails.PhoneNumbers));
    }

    [Fact]
    public void Validate_InvalidItem_ValidationErrorKeyedByItemAndProperty()
    {
        var result = _validator.TestValidate(Details([new UpdateEmailAddress { Address = "a@x.test", IsPrimary = true }, new UpdateEmailAddress { Address = "no-at-sign" }], [new UpdatePhoneNumber { Number = "1234", IsPrimary = true }]));

        result.ShouldHaveValidationErrorFor("EmailAddresses[1].Address");
        result.ShouldNotHaveValidationErrorFor("EmailAddresses[0].Address");
        result.ShouldHaveValidationErrorFor("PhoneNumbers[0].Number");
    }

    [Fact]
    public void Validate_400000NullItems_OneValidationErrorForEachListAndFast()
    {
        var emailAddresses = new UpdateEmailAddress[400_000];
        var phoneNumbers = new UpdatePhoneNumber[400_000];
        var stopwatch = Stopwatch.StartNew();

        var result = _validator.TestValidate(Details(emailAddresses, phoneNumbers));

        result.Errors.Select(x => x.PropertyName).Should().Equal(nameof(UpdateContactDetails.EmailAddresses), nameof(UpdateContactDetails.PhoneNumbers));
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Validate_NullItem_ValidationErrorWithoutException()
        => _validator.TestValidate(Details([null!], [null!])).ShouldHaveValidationErrorFor("EmailAddresses[0]");

    private static UpdateContactDetails Details(IReadOnlyList<UpdateEmailAddress> emailAddresses, IReadOnlyList<UpdatePhoneNumber> phoneNumbers) => new() { EmailAddresses = emailAddresses, PhoneNumbers = phoneNumbers };

    private static List<UpdateEmailAddress> Emails(int count, int primaryCount = 1) => [.. Enumerable.Range(0, count).Select(x => new UpdateEmailAddress { Address = $"a{x}@x.test", IsPrimary = x < primaryCount })];

    private static List<UpdatePhoneNumber> Phones(int count, int primaryCount = 1) => [.. Enumerable.Range(0, count).Select(x => new UpdatePhoneNumber { Number = $"+1555010000{x}", IsPrimary = x < primaryCount })];
}
