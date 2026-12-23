using AwesomeAssertions;
using Desic.Application.Iso3166Countries;
using Desic.Domain.EntityTypes;
using Desic.Domain.Iso3166Countries;
using Desic.Shared.Extensions;

namespace Desic.Application.Tests.Unit.Iso3166Countries;

public class Iso3166CountryViewTests
{
    [Fact]
    public void Contructor_WithIso3166CountryEntity_AllPropertiesMappedCorrectly()
    {
        // arrange
        var entity = new Iso3166Country
        {
            Id = 1.ToGuid(),
            CreatedById = 2.ToGuid(),
            CreatedByName = "ExpectedCreatedByName",
            CreatedByTypeId = SystemEntityTypes.Process.Id,
            CreatedOn = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            ModifiedById = 3.ToGuid(),
            ModifiedByName = "ExpectedModifiedByName",
            ModifiedByTypeId = SystemEntityTypes.User.Id,
            ModifiedOn = new DateTime(2020, 1, 2, 0, 0, 0, DateTimeKind.Utc),
            IsoId = 1,
            Alpha2 = "aa",
            Alpha3 = "bbb",
            Name = "ExpectedName",
        };
        var expected = new Iso3166CountryView
        {
            Id = entity.Id,
            Created = new() { By = new() { Id = entity.CreatedById, Name = entity.CreatedByName, Type = new() { Key = SystemEntityTypes.Process.Key, Name = SystemEntityTypes.Process.Name } }, On = entity.CreatedOn },
            Modified = new() { By = new() { Id = entity.ModifiedById, Name = entity.ModifiedByName, Type = new() { Key = SystemEntityTypes.User.Key, Name = SystemEntityTypes.User.Name } }, On = entity.ModifiedOn },
            IsoId = entity.IsoId,
            Alpha2 = entity.Alpha2,
            Alpha3 = entity.Alpha3,
            Name = entity.Name,
        };

        // act
        var result = new Iso3166CountryView(entity);

        // assert
        result.Should().BeEquivalentTo(expected);
    }
}
