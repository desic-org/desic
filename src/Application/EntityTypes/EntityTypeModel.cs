using Desic.Domain.EntityTypes;
using System.Diagnostics.CodeAnalysis;

namespace Desic.Application.EntityTypes;

public class EntityTypeModel : IReadOnlyEntityType
{
    public EntityTypeModel() { }

    [SetsRequiredMembers]
    public EntityTypeModel(IReadOnlyEntityType source) : this()
    {
        Key = source.Key;
        Name = source.Name;
    }

    /// <summary>Identifies the entity type, e.g. <c>user</c>. Use this value in filters.</summary>
    public required string Key { get; set; }
    public required string Name { get; set; }
}
