using Desic.Application.Common.Models;
using Desic.Domain.Processes;
using System.Diagnostics.CodeAnalysis;

namespace Desic.Application.Processes;

// for the list and for a single process, because both return the same values
public class ProcessModel : ModifiableModel
{
    public ProcessModel() : base() { }

    [SetsRequiredMembers]
    public ProcessModel(Process entity) : base(entity)
    {
        CompletedOn = entity.CompletedOn;
        EndedOn = entity.FailedOn ?? entity.CompletedOn; // here and not in the query: a date that is calculated in a query isn't marked as UTC; ProcessesOrderer has the same rule
        FailedOn = entity.FailedOn;
        Message = entity.Message;
        Name = entity.Name;
        StartedOn = entity.StartedOn;
        Status = entity.Status;
    }

    public DateTime? CompletedOn { get; set; }
    /// <summary>When the process ended: <c>failedOn</c> if it has a value, otherwise <c>completedOn</c>.</summary>
    public DateTime? EndedOn { get; set; }
    public DateTime? FailedOn { get; set; }
    /// <summary>What went wrong, only for a process that failed. This is a technical error, and a long one is cut off.</summary>
    public string? Message { get; set; }
    public required string Name { get; set; }
    public DateTime? StartedOn { get; set; }
    public ProcessStatus Status { get; set; }
}
