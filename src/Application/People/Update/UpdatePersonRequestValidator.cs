using FluentValidation;

namespace Desic.Application.People.Update;

// runs in the mediator pipeline (ValidationBehavior) before the handler
public class UpdatePersonRequestValidator : AbstractValidator<UpdatePersonRequest>
{
    public UpdatePersonRequestValidator()
    {
        // the property name is cleared so failures are keyed as in the request body (e.g. "DisplayName", not "Model.DisplayName")
        RuleFor(x => x.Model).SetValidator(new UpdatePersonValidator()).OverridePropertyName(string.Empty);
    }
}
