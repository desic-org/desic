using Desic.Application.People;
using Desic.Domain.Roles;
using FluentValidation;

namespace Desic.Application.Roles.Create;

public class CreateRoleValidator : AbstractValidator<CreateRole>
{
    public CreateRoleValidator()
    {
        // the rule of the names of people, which refuses spaces around it and most invisible characters: with those it would look the same as another role
        RuleFor(x => x.Name).ValidRequiredName(Role.MaxLengthName);
    }
}
