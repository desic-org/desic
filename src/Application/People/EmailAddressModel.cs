using Desic.Application.Common.Models;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;

namespace Desic.Application.People;

public class EmailAddressModel : BaseModel
{
    public EmailAddressModel() : base() { }
    public EmailAddressModel(EmailAddress entity) : base(entity) { }
    public required string Address { get; set; }
    /// <summary>Whether this is the address that the person prefers.</summary>
    public required bool IsPrimary { get; set; }
    /// <summary>Whether the identity provider says that this address belongs to the person. This is <c>false</c> for each address with the source <c>User</c>.</summary>
    public required bool IsVerified { get; set; }
    public required ValueSource Source { get; set; }
}
