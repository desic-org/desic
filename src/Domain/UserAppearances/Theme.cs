using System.Text.Json.Serialization;

namespace Desic.Domain.UserAppearances;

/// <summary>
/// <c>System</c> follows the setting of the device. <c>Light</c> and <c>Dark</c> don't depend on the device.
/// </summary>
// stored as an int, so never renumber; serialized by name for the api, so never rename
[JsonConverter(typeof(JsonStringEnumConverter<Theme>))]
public enum Theme
{
    System = 0, // the setting of the user's device
    Light = 1,
    Dark = 2,
}
