using FluentValidation;

namespace Desic.Application.Users.Access.Change;

// runs in the mediator pipeline (ValidationBehavior) before the handler
public class ChangeUserAccessRequestValidator : AbstractValidator<ChangeUserAccessRequest>
{
    public ChangeUserAccessRequestValidator()
    {
        // the property name is cleared so failures are keyed as in the request body (e.g. "AddRoleIds[0]", not "Model.AddRoleIds[0]")
        RuleFor(x => x.Model).SetValidator(new ChangeUserAccessValidator()).OverridePropertyName(string.Empty);
    }
}
