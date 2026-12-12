using Desic.Application.Common.Models;
using Desic.Domain.People;
using Desic.Domain.PhoneNumbers;

namespace Desic.Application.People;

public class PhoneNumberModel : BaseModel
{
    public PhoneNumberModel() : base() { }
    public PhoneNumberModel(PhoneNumber entity) : base(entity) { }
    public required string Number { get; set; }
    public required bool IsPrimary { get; set; }
    public required bool IsVerified { get; set; }
    public required ValueSource Source { get; set; }
}
