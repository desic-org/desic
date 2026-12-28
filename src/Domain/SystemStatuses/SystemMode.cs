using System.Text.Json.Serialization;

namespace Desic.Domain.SystemStatuses;

/// <summary>
/// <c>Normal</c>: everything works. <c>ReadOnly</c>: you can still get everything, but the only things that can be changed are your own preferences and this mode. <c>Down</c>: only the operations of SystemStatus work, all others answer with a 503. <c>Down</c> is stricter than <c>ReadOnly</c>, and <c>ReadOnly</c> is stricter than <c>Normal</c>.
/// </summary>
// stored as an int, so never renumber: a higher value is stricter, and a value that this version doesn't know counts as Down; serialized by name for the api, so never rename
[JsonConverter(typeof(JsonStringEnumConverter<SystemMode>))]
public enum SystemMode
{
    Normal = 0,
    ReadOnly = 1, // everything can be read, only what has ISavedWhileReadOnly can be saved
    Down = 2, // the api refuses requests, and nothing can be saved
}
