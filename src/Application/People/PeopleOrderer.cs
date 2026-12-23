using Desic.Application.Common.Infrastructure;
using Desic.Domain.People;

namespace Desic.Application.People;

internal sealed class PeopleOrderer : SoftDeletableOrderer<PeopleOrderingProperty, Person>
{
    public PeopleOrderer() : base(id: PeopleOrderingProperty.Id, createdOn: PeopleOrderingProperty.CreatedOn, modifiedOn: PeopleOrderingProperty.ModifiedOn, deletedOn: PeopleOrderingProperty.DeletedOn)
    {
        Map(PeopleOrderingProperty.DisplayName, x => x.DisplayName);
        Map(PeopleOrderingProperty.FamilyName, x => x.FamilyName);
        Map(PeopleOrderingProperty.GivenName, x => x.GivenName);
    }
}
