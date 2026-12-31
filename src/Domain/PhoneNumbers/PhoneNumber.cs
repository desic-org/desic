using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;
using Desic.Domain.People;

namespace Desic.Domain.PhoneNumbers;

// a phone number of a person; not unique, and it never identifies a login, links accounts or grants anything
// anything security-relevant uses only IsVerified rows; IsPrimary is a preference, not something to trust
// a phone number isn't deleted with its person, so a query that only reads these (also only verified ones) has to check that the person isn't deleted
public class PhoneNumber : SoftDeletableEntity, IStaticEntityType, IPersonDetail
{
    public static SystemEntityType ClassEntityType => SystemEntityTypes.PhoneNumber;
    public override SystemEntityType SystemEntityType => ClassEntityType;

    public Guid PersonId { get; set; }
    public required string Number { get; set; }
    public bool IsPrimary { get; set; }
    public bool IsVerified { get; set; }
    public ValueSource Source { get; set; }

    public const int MaxLengthNumber = 16;
    // E.164: "+", a first digit other than 0 and up to 14 more digits; "$" alone would allow a newline at the end
    public const string RegexNumber = @"^\+[1-9][0-9]{1,14}$(?!\n)";
}
