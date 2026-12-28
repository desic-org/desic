using System.Text.Json.Serialization;

namespace Desic.Application.Users;

// entries alphabetized except potentially the first which should be the desired default value
// recommended: each entry name exactly matches the corresponding property name in the domain entity
/// <summary>
/// <c>Username</c> is the default. <c>IsActive</c> puts disabled users first. <c>DeletedOn</c> puts users who aren't deleted first. With <c>Asc=false</c> it is the other way around.
/// </summary>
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
