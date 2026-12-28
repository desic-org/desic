using Desic.Application.Common;

namespace Desic.Application.Processes;

internal static class ProcessErrors
{
    internal static NotFoundError NotFound(Guid id) => new(NotFoundItem.Process, $"Process with id '{id}' was not found");
}
