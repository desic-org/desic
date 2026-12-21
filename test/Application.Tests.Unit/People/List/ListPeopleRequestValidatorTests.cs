using AwesomeAssertions;
using Desic.Application.Common.Models;
using Desic.Application.People;
using Desic.Application.People.List;
using Desic.Domain.People;

namespace Desic.Application.Tests.Unit.People.List;

public class ListPeopleRequestValidatorTests
{
    private readonly ListPeopleRequestValidator _validator = new();

    [Theory]
    [InlineData(null)]
    [InlineData("a")]
    [InlineData(200)] // the length of a display name
    public void Validate_NameContainsWithinLimit_Valid(object? text)
    {
        var value = text is int length ? new string('a', length) : (string?)text;
        _validator.Validate(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { NameContains = value } }).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_NameContainsOneTooLong_InvalidWithErrorKeyedByQueryParameter()
    {
        var result = _validator.Validate(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, Filter = new PeopleFilter { NameContains = new string('a', Person.MaxLengthDisplayName + 1) } });

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.PropertyName.Should().Be(nameof(PeopleFilter.NameContains));
    }

    [Fact]
    public void Validate_SamePropertyTwice_Invalid()
        => _validator.Validate(new ListPeopleRequest { CurrentUser = TestCallers.Nobody, OrderingMethod = new OrderingMethod<PeopleOrderingProperty> { OrderBy = [new(), new()] } }).IsValid.Should().BeFalse();
}
