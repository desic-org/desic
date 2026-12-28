using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using FluentValidation;

namespace Desic.Application.Common.Validators;

public class OrderingMethodValidator : AbstractValidator<IOrderingMethod>
{
    public OrderingMethodValidator()
    {
        RuleFor(o => o.OrderBy)
            .NotEmpty()
            .Must(x => x.Count <= OrderingMethods.MaximumOrderByCount).WithMessage($"{nameof(IOrderingMethod.OrderBy)} can have at most {OrderingMethods.MaximumOrderByCount} values")
            .Must(x => !x.GroupBy(x => x.Property).Any(x => x.Count() > 1)).WithMessage($"Each {nameof(IOrderingMethod.OrderBy)} value can be used only once");
    }
}
