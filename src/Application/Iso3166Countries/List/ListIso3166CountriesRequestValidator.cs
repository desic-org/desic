using Desic.Application.Common.Validators;
using Desic.Domain.Iso3166Countries;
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
        // no name is longer, so a longer search text can't match anything and only makes the database work harder
        RuleFor(x => x.Filter.NameContains).MaximumLength(Iso3166Country.MaxLengthName).OverridePropertyName(nameof(Iso3166CountriesFilter.NameContains));
    }
}
