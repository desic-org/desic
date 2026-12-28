using FluentValidation;

namespace Desic.Application.Roles.ChangePermissions;

// runs in the mediator pipeline (ValidationBehavior) before the handler
public class ChangeRolePermissionsRequestValidator : AbstractValidator<ChangeRolePermissionsRequest>
{
    public ChangeRolePermissionsRequestValidator()
    {
        // the property name is cleared so failures are keyed as in the request body (e.g. "AddPermissions[0]", not "Model.AddPermissions[0]")
        RuleFor(x => x.Model).SetValidator(new ChangeRolePermissionsValidator()).OverridePropertyName(string.Empty);
    }
}
