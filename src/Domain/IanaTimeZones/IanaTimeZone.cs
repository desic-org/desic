using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;
using Desic.Domain.People;

namespace Desic.Domain.IanaTimeZones;

// the time zones that a person can choose, only changed by seeding; Person.TimeZone has the name, without a foreign key
public class IanaTimeZone : SeedableSoftDeletableEntity, IStaticEntityType, IReadOnlyNameable
{
    public static SystemEntityType ClassEntityType => SystemEntityTypes.IanaTimeZone;
    public override SystemEntityType SystemEntityType => ClassEntityType;

    public required string Name { get; set; } // e.g. Europe/Amsterdam
    public Guid? CountryId { get; set; } // null for UTC
    public string? Comments { get; set; } // tells the time zones of one country apart

    public const int MaxLengthName = Person.MaxLengthTimeZone;
    public const int MaxLengthComments = 100;
}
