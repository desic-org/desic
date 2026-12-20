using Desic.Application.Common.Validators;
using FluentValidation;

namespace Desic.Application.Iso3166Countries.List;

// runs in the mediator pipeline (ValidationBehavior) before the handler
public class ListIso3166CountriesRequestValidator : AbstractValidator<ListIso3166CountriesRequest>
{
    public ListIso3166CountriesRequestValidator()
    {
        // the property names are cleared so failures are keyed by the query parameter ("OrderBy", not "OrderingMethod.OrderBy")
        RuleFor(x => x.Filter).SetValidator(new ModifiableFilterValidator()).OverridePropertyName(string.Empty);
        RuleFor(x => x.OrderingMethod).SetValidator(new OrderingMethodValidator()).OverridePropertyName(string.Empty);
    }
}
