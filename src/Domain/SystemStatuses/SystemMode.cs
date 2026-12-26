using System.Text.Json.Serialization;

namespace Desic.Domain.SystemStatuses;

// stored as an int, so never renumber: a higher value is stricter, and a value that this version doesn't know counts as Down; serialized by name for the api, so never rename
[JsonConverter(typeof(JsonStringEnumConverter<SystemMode>))]
public enum SystemMode
{
    Normal = 0,
    ReadOnly = 1, // everything can be read, only what has ISavedWhileReadOnly can be saved
    Down = 2, // the api refuses requests, and nothing can be saved
}
