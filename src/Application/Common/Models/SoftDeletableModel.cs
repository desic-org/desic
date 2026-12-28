using Desic.Application.Common.Extensions;

namespace Desic.Application.Common.Models;

public abstract class SoftDeletableModel : ModifiableModel, Interfaces.ISoftDeletable
{
    protected SoftDeletableModel() : base() { }
    protected SoftDeletableModel(Domain.Common.Interfaces.IReadOnlySoftDeletableEntity from) : base(from)
    {
        this.MapDeleted(from);
    }
    /// <summary>When and by whom the item was deleted. Only there if it is deleted.</summary>
    public RequiredOnByType? Deleted { get; set; } // null (and so left out of responses) unless the item is deleted
}
