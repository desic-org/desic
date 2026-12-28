using System.Text.Json.Serialization;

namespace Desic.Application.Labels;

// entries alphabetized except potentially the first which should be the desired default value
// recommended: each entry name exactly matches the corresponding property name in the domain entity
[JsonConverter(typeof(JsonStringEnumConverter<LabelsOrderingProperty>))]
public enum LabelsOrderingProperty
{
    Name, // default value
    CreatedOn,
    Id,
    ModifiedOn,
}
