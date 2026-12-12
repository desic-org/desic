using Desic.Domain.PhoneNumbers;
using FluentValidation;

namespace Desic.Application.People.UpdateContactDetails;

public class UpdatePhoneNumberValidator : AbstractValidator<UpdatePhoneNumber>
{
    public UpdatePhoneNumberValidator()
    {
        RuleFor(x => x.Number).Cascade(CascadeMode.Stop).NotEmpty().MaximumLength(PhoneNumber.MaxLengthNumber).Matches(PhoneNumber.RegexNumber);
    }
}
