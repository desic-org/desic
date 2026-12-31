using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;
using Desic.Domain.People;

namespace Desic.Domain.EmailAddresses;

// an email address of a person; not unique, and it never identifies a login, links accounts or grants anything
// anything security-relevant uses only IsVerified rows; IsPrimary is a preference, not something to trust
// an email address isn't deleted with its person, so a query that only reads these (also only verified ones) has to check that the person isn't deleted
public class EmailAddress : SoftDeletableEntity, IStaticEntityType, IPersonDetail
{
    public static SystemEntityType ClassEntityType => SystemEntityTypes.EmailAddress;
    public override SystemEntityType SystemEntityType => ClassEntityType;

    public Guid PersonId { get; set; }
    public required string Address { get; set; }
    public bool IsPrimary { get; set; }
    public bool IsVerified { get; set; }
    public ValueSource Source { get; set; }

    public const int MaxLengthAddress = 254;
    // exactly one "@" and no whitespace or excluded character; "$" alone would allow a newline at the end
    public const string RegexAddress = $@"^[^@\s{Person.ExcludedCharacters}]+@[^@\s{Person.ExcludedCharacters}]+$(?!\n)";
}
