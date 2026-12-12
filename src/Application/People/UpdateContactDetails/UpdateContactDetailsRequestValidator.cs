using FluentValidation;

namespace Desic.Application.People.UpdateContactDetails;

// runs in the mediator pipeline (ValidationBehavior) before the handler
public class UpdateContactDetailsRequestValidator : AbstractValidator<UpdateContactDetailsRequest>
{
    public UpdateContactDetailsRequestValidator()
    {
        // the property name is cleared so failures are keyed as in the request body (e.g. "EmailAddresses[0].Address", not "Model.EmailAddresses[0].Address")
        RuleFor(x => x.Model).SetValidator(new UpdateContactDetailsValidator()).OverridePropertyName(string.Empty);
    }
}
