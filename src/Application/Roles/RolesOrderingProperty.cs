using System.ComponentModel;
using System.Text.Json.Serialization;

namespace Desic.Application.Roles;

// entries alphabetized except potentially the first which should be the desired default value
// recommended: each entry name exactly matches the corresponding property name in the domain entity
[Description("NameMatch puts the best matches for NameContains first: names that are exactly the text, then names that start with it, then names with a later word that starts with it, then all others, ignoring case. Add Name to order the names within these groups. Without NameContains it is the same as Name")]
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
