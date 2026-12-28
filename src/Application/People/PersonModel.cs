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
    /// <summary>The name to show for this person. Some people have none, e.g. if their access token has no name.</summary>
    public string? DisplayName { get; set; }
    public required ValueSource DisplayNameSource { get; set; }
    public string? GivenName { get; set; }
    public required ValueSource GivenNameSource { get; set; }
    public string? FamilyName { get; set; }
    public required ValueSource FamilyNameSource { get; set; }
    /// <summary>The language and region that the person wants, e.g. for how a site shows dates. See <c>GET /v1/cldr-locales</c>.</summary>
    public string? Locale { get; set; }
    public required ValueSource LocaleSource { get; set; }
    /// <summary>The time zone of the person, see <c>GET /v1/iana-time-zones</c>.</summary>
    public string? TimeZone { get; set; }
    public required ValueSource TimeZoneSource { get; set; }
    /// <summary>The id of the user of this person. Only there if the person has a user.</summary>
    public Guid? UserId { get; set; }
    /// <summary>The primary one is the first. An empty list means that the person has none. Only there if you have the permission <c>people.read-contact-details</c>, or if this is your own person. The answer to creating a person never has them.</summary>
    public IReadOnlyList<EmailAddressModel>? EmailAddresses { get; set; }
    /// <summary>The primary one is the first. An empty list means that the person has none. Only there if you have the permission <c>people.read-contact-details</c>, or if this is your own person. The answer to creating a person never has them.</summary>
    public IReadOnlyList<PhoneNumberModel>? PhoneNumbers { get; set; }
    [JsonIgnore] // returned by the Api in the ETag header instead
    public Guid Version { get; set; }
}
