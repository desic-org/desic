using Desic.Application.Common.Models;
using Desic.Domain.EmailAddresses;
using Desic.Domain.People;

namespace Desic.Application.People;

public class EmailAddressModel : BaseModel
{
    public EmailAddressModel() : base() { }
    public EmailAddressModel(EmailAddress entity) : base(entity) { }
    public required string Address { get; set; }
    public required bool IsPrimary { get; set; }
    public required bool IsVerified { get; set; }
    public required ValueSource Source { get; set; }
}
