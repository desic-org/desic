using Desic.Application.Common.Interfaces;
using Desic.Application.Common.Models;
using Desic.Application.Iso3166Countries;
using Desic.Application.Iso3166Countries.List;
using Desic.Domain.Iso3166Countries;
using FluentValidation.TestHelper;

namespace Desic.Application.Tests.Unit.Iso3166Countries.List;

public class ListIso3166CountriesRequestValidatorTests
{
    private readonly ListIso3166CountriesRequestValidator _validator = new();

    [Fact]
    public void Validate_DefaultRequest_NoValidationErrors()
    {
        // arrange
        var request = new ListIso3166CountriesRequest();

        // act
        var result = _validator.TestValidate(request);

        // assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_OrderingMethodWithoutOrderBy_ValidationErrorKeyedByOrderingMethodPropertyName()
    {
        // arrange
        var request = new ListIso3166CountriesRequest { OrderingMethod = new OrderingMethod<Iso3166CountriesOrderingProperty> { OrderBy = [] } };

        // act
        var result = _validator.TestValidate(request);

        // assert
        // keyed as before validation moved to the request (not "OrderingMethod.OrderBy")
        result.ShouldHaveValidationErrorFor(nameof(IOrderingMethod.OrderBy));
    }

    [Fact]
    public void Validate_NameContains_OnlyInvalidWhenLongerThanAnyName()
    {
        _validator.TestValidate(Request(Iso3166Country.MaxLengthName)).ShouldNotHaveAnyValidationErrors();
        _validator.TestValidate(Request(Iso3166Country.MaxLengthName + 1)).ShouldHaveValidationErrorFor(nameof(Iso3166CountriesFilter.NameContains)).Only();

        static ListIso3166CountriesRequest Request(int length) => new() { Filter = new Iso3166CountriesFilter { NameContains = new string('a', length) } };
    }
}
