using Desic.Application.Common.Models;
using FluentValidation;

namespace Desic.Application.Common.Validators;

public class CreatableFilterValidator : AbstractValidator<CreatableFilter>
{
    public CreatableFilterValidator()
    {
        Include(new BaseFilterValidator());
        RuleFor(x => x.CreatedById).ValidValueCount();
        RuleFor(x => x.CreatedByTypeKey).ValidEntityTypeKeys();
    }
}
