using Desic.Application.Common.Models;
using Desic.Domain.Common.Entities;
using Desic.Domain.People;
using System.Text.Json.Serialization;

namespace Desic.Application.People;

// the email addresses and phone numbers are null (and so left out of responses) when the caller may not see them
public class PersonModel : SoftDeletableModel
{
    public PersonModel() : base() { }
    public PersonModel(SoftDeletableEntity entity) : base(entity) { }
    public string? DisplayName { get; set; }
    public required ValueSource DisplayNameSource { get; set; }
    public string? GivenName { get; set; }
    public required ValueSource GivenNameSource { get; set; }
    public string? FamilyName { get; set; }
    public required ValueSource FamilyNameSource { get; set; }
    public string? Locale { get; set; }
    public required ValueSource LocaleSource { get; set; }
    public string? TimeZone { get; set; }
    public required ValueSource TimeZoneSource { get; set; }
    public Guid? UserId { get; set; }
    public IReadOnlyList<EmailAddressModel>? EmailAddresses { get; set; }
    public IReadOnlyList<PhoneNumberModel>? PhoneNumbers { get; set; }
    [JsonIgnore] // returned by the Api in the ETag header instead
    public Guid Version { get; set; }
}
