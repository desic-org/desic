using FluentValidation;

namespace Desic.Application.Roles.Update;

// runs in the mediator pipeline (ValidationBehavior) before the handler
public class UpdateRoleRequestValidator : AbstractValidator<UpdateRoleRequest>
{
    public UpdateRoleRequestValidator()
    {
        // the property name is cleared so failures are keyed as in the request body (e.g. "Name", not "Model.Name")
        RuleFor(x => x.Model).SetValidator(new UpdateRoleValidator()).OverridePropertyName(string.Empty);
    }
}
