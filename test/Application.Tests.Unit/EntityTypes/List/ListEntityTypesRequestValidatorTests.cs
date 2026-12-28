using Desic.Application.Common.Interfaces;
using Desic.Application.Common.Models;
using Desic.Application.EntityTypes;
using Desic.Application.EntityTypes.List;
using Desic.Domain.EntityTypes;
using FluentValidation.TestHelper;

namespace Desic.Application.Tests.Unit.EntityTypes.List;

public class ListEntityTypesRequestValidatorTests
{
    private readonly ListEntityTypesRequestValidator _validator = new();

    [Fact]
    public void Validate_DefaultRequest_NoValidationErrors()
    {
        // arrange
        var request = new ListEntityTypesRequest();

        // act
        var result = _validator.TestValidate(request);

        // assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_OrderingMethodWithoutOrderBy_ValidationErrorKeyedByOrderingMethodPropertyName()
    {
        // arrange
        var request = new ListEntityTypesRequest { OrderingMethod = new OrderingMethod<EntityTypesOrderingProperty> { OrderBy = [] } };

        // act
        var result = _validator.TestValidate(request);

        // assert
        // keyed as before validation moved to the request (not "OrderingMethod.OrderBy")
        result.ShouldHaveValidationErrorFor(nameof(IOrderingMethod.OrderBy));
    }

    [Fact]
    public void Validate_NameContainsWithinLimit_Valid()
        => _validator.TestValidate(new ListEntityTypesRequest { Filter = new() { NameContains = new string('a', EntityType.MaxLengthName) } }).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_NameContainsOneTooLong_ValidationErrorKeyedByQueryParameter()
        => _validator.TestValidate(new ListEntityTypesRequest { Filter = new() { NameContains = new string('a', EntityType.MaxLengthName + 1) } }).ShouldHaveValidationErrorFor(nameof(EntityTypesFilter.NameContains)).Only();

    [Fact]
    public void Validate_EmptyListOfIds_ValidationErrorKeyedByQueryParameter()
        => _validator.TestValidate(new ListEntityTypesRequest { Filter = new() { Id = [] } }).ShouldHaveValidationErrorFor(nameof(EntityTypesFilter.Id)).Only();
}
