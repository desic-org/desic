using System.Text.Json.Serialization;

namespace Desic.Application.Roles;

// entries alphabetized except potentially the first which should be the desired default value
// recommended: each entry name exactly matches the corresponding property name in the domain entity
[JsonConverter(typeof(JsonStringEnumConverter<RolesOrderingProperty>))]
public enum RolesOrderingProperty
{
    Name, // default value
    CreatedOn,
    DeletedOn,
    Id,
    ModifiedOn,
}
