using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Validators;
using Desic.Application.Users;
using Desic.Shared.Extensions;

namespace Desic.Application.Tests.Unit.Common.Validators;

public class BaseFilterValidatorTests
{
    private readonly BaseFilterValidator _validator = new();

    [Fact]
    public void Validate_NoId_Valid() => _validator.Validate(new UsersFilter()).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    public void Validate_AllowedNumberOfIds_Valid(int count) => _validator.Validate(NewFilter(count)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData(0)] // an empty list, e.g. ?Id[]=1
    [InlineData(51)]
    public void Validate_OtherNumberOfIds_OneErrorForId(int count)
    {
        var error = _validator.Validate(NewFilter(count)).Errors.Should().ContainSingle().Subject;
        error.PropertyName.Should().Be("Id");
        error.ErrorMessage.Should().Be("Id must have 1 to 50 values, each as its own parameter");
    }

    [Fact]
    public void MaximumValueCount_SameInDescriptionAndNotMoreThanAListReturnsByDefault() // otherwise looking up items by id would silently miss some
    {
        Filters.DescriptionId.Should().Contain($"at most {Filters.MaximumValueCount})");
        Filters.MaximumValueCount.Should().BeLessThanOrEqualTo(ListRequests.DefaultCount);
    }

    private static UsersFilter NewFilter(int count) => new() { Id = [.. Enumerable.Range(1, count).Select(x => x.ToGuid())] };
}
