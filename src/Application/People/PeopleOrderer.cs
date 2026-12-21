using Desic.Application.Common.Infrastructure;
using Desic.Domain.People;

namespace Desic.Application.People;

internal sealed class PeopleOrderer : EnumQueryableOrderer<PeopleOrderingProperty, Person>
{
    public PeopleOrderer()
    {
        Map(PeopleOrderingProperty.CreatedOn, x => x.CreatedOn);
        Map(PeopleOrderingProperty.DeletedOn, x => x.DeletedOn);
        Map(PeopleOrderingProperty.DisplayName, x => x.DisplayName);
        Map(PeopleOrderingProperty.FamilyName, x => x.FamilyName);
        Map(PeopleOrderingProperty.GivenName, x => x.GivenName);
        Map(PeopleOrderingProperty.Id, x => x.Id);
        Map(PeopleOrderingProperty.ModifiedOn, x => x.ModifiedOn);
    }
}
