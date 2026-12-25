using System.Text.Json.Serialization;

namespace Desic.Domain.UserAppearances;

// stored as an int, so never renumber; serialized by name for the api, so never rename
// the frontend decides how each one looks (index.css)
[JsonConverter(typeof(JsonStringEnumConverter<MainColor>))]
public enum MainColor
{
    Blue = 0,
    Purple = 1,
    Teal = 2,
    Green = 3,
}
