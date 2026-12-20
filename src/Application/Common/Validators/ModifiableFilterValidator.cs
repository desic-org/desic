using Desic.Application.Common.Models;
using FluentValidation;

namespace Desic.Application.Common.Validators;

public class ModifiableFilterValidator : AbstractValidator<ModifiableFilter>
{
    public ModifiableFilterValidator()
    {
        Include(new CreatableFilterValidator());
        RuleFor(x => x.ModifiedById).ValidValueCount();
        RuleFor(x => x.ModifiedByTypeKey).ValidEntityTypeKeys();
    }
}
