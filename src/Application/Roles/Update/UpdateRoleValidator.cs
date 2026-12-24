using Desic.Application.People;
using Desic.Domain.Roles;
using FluentValidation;

namespace Desic.Application.Roles.Update;

public class UpdateRoleValidator : AbstractValidator<UpdateRole>
{
    public UpdateRoleValidator()
    {
        RuleFor(x => x.Name).ValidRequiredName(Role.MaxLengthName); // as when creating a role, see CreateRoleValidator
    }
}
