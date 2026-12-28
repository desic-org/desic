using Desic.Application.Common.Validators;
using Desic.Domain.EntityTypes;
using FluentValidation;

namespace Desic.Application.EntityTypes.List;

// runs in the mediator pipeline (ValidationBehavior) before the handler
public class ListEntityTypesRequestValidator : AbstractValidator<ListEntityTypesRequest>
{
    public ListEntityTypesRequestValidator()
    {
        // the property names are cleared so failures are keyed by the query parameter ("OrderBy", not "OrderingMethod.OrderBy")
        RuleFor(x => x.Filter).SetValidator(new BaseFilterValidator()).OverridePropertyName(string.Empty);
        RuleFor(x => x.OrderingMethod).SetValidator(new OrderingMethodValidator()).OverridePropertyName(string.Empty);
        // no name is longer, so a longer search text can't match anything and only makes the database work harder
        RuleFor(x => x.Filter.NameContains).MaximumLength(EntityType.MaxLengthName).OverridePropertyName(nameof(EntityTypesFilter.NameContains));
    }
}
