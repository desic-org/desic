using Desic.Domain.PhoneNumbers;
using FluentValidation;

namespace Desic.Application.People.UpdateContactDetails;

public class UpdatePhoneNumberValidator : AbstractValidator<UpdatePhoneNumber>
{
    // the same for a number that is too long: one with spaces is often refused for its length first
    private const string FormatMessage = "A phone number must start with + and the country code, followed by only digits (15 at most), e.g. +442079460958";

    public UpdatePhoneNumberValidator()
    {
        RuleFor(x => x.Number).Cascade(CascadeMode.Stop).NotEmpty()
            .MaximumLength(PhoneNumber.MaxLengthNumber).WithMessage(FormatMessage)
            .Matches(PhoneNumber.RegexNumber).WithMessage(FormatMessage);
    }
}
