using Desic.Application.Common.Models;
using FluentValidation;

namespace Desic.Application.Common.Validators;

public class BaseFilterValidator : AbstractValidator<BaseFilter>
{
    public BaseFilterValidator()
    {
        RuleFor(x => x.Id).ValidValueCount();
    }
}
