using System.Text.Json.Serialization;

namespace Desic.Application.Roles;

// entries alphabetized except potentially the first which should be the desired default value
// recommended: each entry name exactly matches the corresponding property name in the domain entity
/// <summary>
/// <c>Name</c> is the default. <c>NameMatch</c> puts the best matches for <c>NameContains</c> first: names that are exactly the text, then names that start with it, then names with a later word that starts with it, then all others. Add <c>Name</c> as the next value to order the names within these groups. Without <c>NameContains</c>, <c>NameMatch</c> is the same as <c>Name</c>. <c>DeletedOn</c> puts roles that aren't deleted first. With <c>Asc=false</c> it is the other way around.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<RolesOrderingProperty>))]
public enum RolesOrderingProperty
{
    Name, // default value
    CreatedOn,
    DeletedOn,
    Id,
    ModifiedOn,
    NameMatch, // how well the name matches the filter NameContains, not a property of the entity
}
