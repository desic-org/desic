using FluentValidation;

namespace Desic.Application.People.Create;

// runs in the mediator pipeline (ValidationBehavior) before the handler
public class CreatePersonRequestValidator : AbstractValidator<CreatePersonRequest>
{
    public CreatePersonRequestValidator()
    {
        // the property name is cleared so failures are keyed as in the request body (e.g. "DisplayName", not "Model.DisplayName")
        RuleFor(x => x.Model).SetValidator(new CreatePersonValidator()).OverridePropertyName(string.Empty);
    }
}
