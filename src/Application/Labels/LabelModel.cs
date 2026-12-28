using Desic.Application.Common.Models;
using Desic.Domain.Labels;
using System.Diagnostics.CodeAnalysis;

namespace Desic.Application.Labels;

// for the list and for a single label, because both return the same values
public class LabelModel : ModifiableModel
{
    public LabelModel() : base() { }

    [SetsRequiredMembers]
    public LabelModel(Label entity) : base(entity)
    {
        Name = entity.Name;
    }

    public required string Name { get; set; }
}
