using Desic.Domain.EmailAddresses;
using FluentValidation;

namespace Desic.Application.People.UpdateContactDetails;

public class UpdateEmailAddressValidator : AbstractValidator<UpdateEmailAddress>
{
    public UpdateEmailAddressValidator()
    {
        RuleFor(x => x.Address).Cascade(CascadeMode.Stop).NotEmpty().MaximumLength(EmailAddress.MaxLengthAddress).Matches(EmailAddress.RegexAddress); // the length first, so a long text is not matched
    }
}
