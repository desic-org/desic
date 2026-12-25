using System.Text.Json.Serialization;

namespace Desic.Domain.UserAppearances;

// stored as an int, so never renumber; serialized by name for the api, so never rename
[JsonConverter(typeof(JsonStringEnumConverter<Theme>))]
public enum Theme
{
    System = 0, // the setting of the user's device
    Light = 1,
    Dark = 2,
}
