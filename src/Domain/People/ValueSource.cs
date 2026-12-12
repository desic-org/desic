using System.Text.Json.Serialization;

namespace Desic.Domain.People;

// where a value of a person (or one of its contact details) comes from
// stored as an int, so never renumber; serialized by name for the api, so never rename
// this is the only serialization attribute in Domain
[JsonConverter(typeof(JsonStringEnumConverter<ValueSource>))]
public enum ValueSource
{
    User = 0,
    IdentityProvider = 1,
}
