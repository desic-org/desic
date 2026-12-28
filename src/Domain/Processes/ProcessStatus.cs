using System.Text.Json.Serialization;

namespace Desic.Domain.Processes;

/// <summary>
/// <c>NotStarted</c>: the process has no <c>startedOn</c>. <c>Started</c>: it started, but didn't end. It can still be busy, or it stopped unexpectedly, e.g. because of a crash. <c>Failed</c>: it ended with an error, see <c>message</c>. <c>Completed</c>: it ended without an error.
/// </summary>
// serialized by name for the api, so never rename a value; QueryableExtensions of the processes in Application has a filter for each one
[JsonConverter(typeof(JsonStringEnumConverter<ProcessStatus>))]
public enum ProcessStatus
{
    NotStarted,
    Started,
    Failed,
    Completed,
}
