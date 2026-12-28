using Desic.Application.Common.Models;
using Desic.Domain.EntityTypes;
using System.Diagnostics.CodeAnalysis;

namespace Desic.Application.EntityTypes;

public class EntityTypeModel : BaseModel, IReadOnlyEntityType
{
    public EntityTypeModel() { }

    [SetsRequiredMembers]
    public EntityTypeModel(EntityType source) : base(source)
    {
        Key = source.Key;
        Name = source.Name;
    }

    /// <summary>A short name for the entity type that never changes, e.g. <c>user</c>. Filters such as <c>CreatedByTypeKey</c> use this value, and not the <c>id</c>.</summary>
    public required string Key { get; set; }
    public required string Name { get; set; }
}
