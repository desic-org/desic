using System.Text.Json.Serialization;

namespace Desic.Application.Processes;

// entries alphabetized except potentially the first which should be the desired default value
// recommended: each entry name exactly matches the corresponding property name in the domain entity
/// <summary>
/// <c>Name</c> is the default. With <c>StartedOn</c> the processes without a start come first, and with <c>EndedOn</c> the ones without an end. With <c>Asc=false</c> they come last.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ProcessesOrderingProperty>))]
public enum ProcessesOrderingProperty
{
    Name, // default value
    CreatedOn,
    EndedOn, // calculated, not a property of the entity
    Id,
    ModifiedOn,
    StartedOn,
}
