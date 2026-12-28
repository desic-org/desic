using Desic.Application.Common.Infrastructure;
using Desic.Domain.Labels;

namespace Desic.Application.Labels;

internal sealed class LabelsOrderer : ModifiableOrderer<LabelsOrderingProperty, Label>
{
    public LabelsOrderer() : base(id: LabelsOrderingProperty.Id, createdOn: LabelsOrderingProperty.CreatedOn, modifiedOn: LabelsOrderingProperty.ModifiedOn)
    {
        Map(LabelsOrderingProperty.Name, x => x.Name);
    }
}
