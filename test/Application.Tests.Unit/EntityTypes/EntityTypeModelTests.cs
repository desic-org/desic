using AwesomeAssertions;
using Desic.Application.EntityTypes;
using Desic.Domain.EntityTypes;
using Desic.Shared.Extensions;

namespace Desic.Application.Tests.Unit.EntityTypes;

public class EntityTypeModelTests
{
    [Fact]
    public void Constructor_WithDomainEntity_AllPropertiesMappedCorrectly()
    {
        // arrange
        var source = new EntityType
        {
            Id = 1.ToGuid(),
            Key = "key1",
            Name = "ExpectedName",
        };
        var expected = new EntityTypeModel
        {
            Id = source.Id,
            Key = source.Key,
            Name = source.Name,
        };

        // act
        var result = new EntityTypeModel(source: source);

        // assert
        result.Should().BeEquivalentTo(expected);
    }
}
