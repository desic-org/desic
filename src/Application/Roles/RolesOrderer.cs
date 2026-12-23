using Desic.Application.Common.Infrastructure;
using Desic.Domain.Roles;

namespace Desic.Application.Roles;

internal sealed class RolesOrderer : SoftDeletableOrderer<RolesOrderingProperty, Role>
{
    public RolesOrderer() : base(id: RolesOrderingProperty.Id, createdOn: RolesOrderingProperty.CreatedOn, modifiedOn: RolesOrderingProperty.ModifiedOn, deletedOn: RolesOrderingProperty.DeletedOn)
    {
        Map(RolesOrderingProperty.Name, x => x.Name);
    }
}
