using Desic.Application.Common;

namespace Desic.Application.Labels;

internal static class LabelErrors
{
    internal static NotFoundError NotFound(Guid id) => new(NotFoundItem.Label, $"Label with id '{id}' was not found");
}
