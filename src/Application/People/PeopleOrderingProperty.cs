using System.Text.Json.Serialization;

namespace Desic.Application.People;

// entries alphabetized except potentially the first which should be the desired default value
// recommended: each entry name exactly matches the corresponding property name in the domain entity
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
