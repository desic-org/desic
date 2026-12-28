using Desic.Application.Common.Models;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;

namespace Desic.Application.People;

public class PhoneNumberModel : BaseModel
{
    public PhoneNumberModel() : base() { }
    public PhoneNumberModel(PhoneNumber entity) : base(entity) { }
    /// <summary>The complete number, e.g. <c>+442079460958</c>.</summary>
    public required string Number { get; set; }
    /// <summary>Whether this is the number that the person prefers.</summary>
    public required bool IsPrimary { get; set; }
    /// <summary>Whether the identity provider says that this number belongs to the person. This is <c>false</c> for each number with the source <c>User</c>.</summary>
    public required bool IsVerified { get; set; }
    public required ValueSource Source { get; set; }
}
