using Desic.Application.Common.Infrastructure;
using Desic.Domain.Roles;

namespace Desic.Application.Roles;

internal sealed class RolesOrderer : EnumQueryableOrderer<RolesOrderingProperty, Role>
{
    public RolesOrderer()
    {
        Map(RolesOrderingProperty.CreatedOn, x => x.CreatedOn);
        Map(RolesOrderingProperty.DeletedOn, x => x.DeletedOn);
        Map(RolesOrderingProperty.Id, x => x.Id);
        Map(RolesOrderingProperty.ModifiedOn, x => x.ModifiedOn);
        Map(RolesOrderingProperty.Name, x => x.Name);
    }
}
