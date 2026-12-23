using System.Text.Json.Serialization;

namespace Desic.Application.Iso3166Countries;

// entries alphabetized except potentially the first which should be the desired default value
// recommended: each entry name exactly matches the corresponding property name in the domain entity
[JsonConverter(typeof(JsonStringEnumConverter<Iso3166CountriesOrderingProperty>))]
public enum Iso3166CountriesOrderingProperty
{
    Name, // default value
    Alpha2,
    Alpha3,
    CreatedOn,
    Id,
    IsoId,
    ModifiedOn,
}
