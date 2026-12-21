using System.Text.Json.Serialization;

namespace Desic.Application.Common.Models;

// whether soft deleted items are returned, see DeletedItemsQueries
[JsonConverter(typeof(JsonStringEnumConverter<DeletedItems>))]
public enum DeletedItems
{
    Exclude, // default value
    Include,
    Only,
}
