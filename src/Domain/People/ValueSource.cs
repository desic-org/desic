using System.Text.Json.Serialization;

namespace Desic.Domain.People;

/// <summary>
/// Where a value comes from. <c>User</c>: you can change the value with this api. A value that is missing also has this source. <c>IdentityProvider</c>: the value comes from the access token of the user, and you can't change it with this api.
/// </summary>
// stored as an int, so never renumber; serialized by name for the api, so never rename
[JsonConverter(typeof(JsonStringEnumConverter<ValueSource>))]
public enum ValueSource
{
    User = 0,
    IdentityProvider = 1,
}
