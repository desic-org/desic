using Desic.Application.Common.Infrastructure;
using Desic.Domain.Users;

namespace Desic.Application.Users;

internal sealed class UsersOrderer : SoftDeletableOrderer<UsersOrderingProperty, User>
{
    public UsersOrderer() : base(id: UsersOrderingProperty.Id, createdOn: UsersOrderingProperty.CreatedOn, modifiedOn: UsersOrderingProperty.ModifiedOn, deletedOn: UsersOrderingProperty.DeletedOn)
    {
        Map(UsersOrderingProperty.IsActive, x => x.IsActive);
        Map(UsersOrderingProperty.Username, x => x.Username);
    }
}
