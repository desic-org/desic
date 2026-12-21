using System.Text.Json.Serialization;

namespace Desic.Application.Users;

// entries alphabetized except potentially the first which should be the desired default value
// recommended: each entry name exactly matches the corresponding property name in the domain entity
[JsonConverter(typeof(JsonStringEnumConverter<UsersOrderingProperty>))]
public enum UsersOrderingProperty
{
    Username, // default value
    CreatedOn,
    DeletedOn,
    Id,
    IsActive,
    ModifiedOn,
}
