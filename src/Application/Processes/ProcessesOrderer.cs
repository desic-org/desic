using Desic.Application.Common.Infrastructure;
using Desic.Domain.Processes;

namespace Desic.Application.Processes;

internal sealed class ProcessesOrderer : ModifiableOrderer<ProcessesOrderingProperty, Process>
{
    public ProcessesOrderer() : base(id: ProcessesOrderingProperty.Id, createdOn: ProcessesOrderingProperty.CreatedOn, modifiedOn: ProcessesOrderingProperty.ModifiedOn)
    {
        Map(ProcessesOrderingProperty.EndedOn, x => x.FailedOn ?? x.CompletedOn); // the same as in ProcessModel
        Map(ProcessesOrderingProperty.Name, x => x.Name);
        Map(ProcessesOrderingProperty.StartedOn, x => x.StartedOn);
    }
}
