using Desic.Application.Common.Extensions;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Roles;

namespace Desic.Application.Roles;

internal sealed class RolesOrderer : SoftDeletableOrderer<RolesOrderingProperty, Role>
{
    public RolesOrderer() : this(nameContains: null)
    {
    }

    // nameContains: the text of the filter with this name, for the order by NameMatch
    public RolesOrderer(string? nameContains) : base(id: RolesOrderingProperty.Id, createdOn: RolesOrderingProperty.CreatedOn, modifiedOn: RolesOrderingProperty.ModifiedOn, deletedOn: RolesOrderingProperty.DeletedOn)
    {
        Map(RolesOrderingProperty.Name, x => x.Name);
        if (nameContains == null) Map(RolesOrderingProperty.NameMatch, x => x.Name);
        else Map(RolesOrderingProperty.NameMatch, TextSearchExtensions.GetMatchGroup<Role>(nameContains, x => x.Name));
    }
}
