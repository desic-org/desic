using Desic.Application.Common.Extensions;

namespace Desic.Application.Common.Models;

public abstract class ModifiableModel : CreatableModel, Interfaces.IModifiable
{
    protected ModifiableModel() : base() { }
    protected ModifiableModel(Domain.Common.Interfaces.IReadOnlyModifiableEntity from) : base(from)
    {
        this.MapModified(from);
    }
    /// <summary>When and by whom the item was last changed. Creating and deleting it also count as a change.</summary>
    public RequiredOnByType Modified { get; set; } = new();
}
