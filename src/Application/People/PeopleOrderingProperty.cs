using System.Text.Json.Serialization;

namespace Desic.Application.People;

// entries alphabetized except potentially the first which should be the desired default value
// recommended: each entry name exactly matches the corresponding property name in the domain entity
/// <summary>
/// <c>DisplayName</c> is the default. <c>DeletedOn</c> puts people who aren't deleted first. With <c>Asc=false</c> it is the other way around.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<PeopleOrderingProperty>))]
public enum PeopleOrderingProperty
{
    DisplayName, // default value
    CreatedOn,
    DeletedOn,
    FamilyName,
    GivenName,
    Id,
    ModifiedOn,
}
