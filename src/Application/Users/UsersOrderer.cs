using Desic.Application.Common.Infrastructure;
using Desic.Domain.Users;

namespace Desic.Application.Users;

internal sealed class UsersOrderer : EnumQueryableOrderer<UsersOrderingProperty, User>
{
    public UsersOrderer()
    {
        Map(UsersOrderingProperty.CreatedOn, x => x.CreatedOn);
        Map(UsersOrderingProperty.DeletedOn, x => x.DeletedOn);
        Map(UsersOrderingProperty.Id, x => x.Id);
        Map(UsersOrderingProperty.IsActive, x => x.IsActive);
        Map(UsersOrderingProperty.ModifiedOn, x => x.ModifiedOn);
        Map(UsersOrderingProperty.Username, x => x.Username);
    }
}
