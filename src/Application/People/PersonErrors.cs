using Desic.Application.Common;

namespace Desic.Application.People;

internal static class PersonErrors
{
    internal static NotFoundError NotFound(Guid id) => new(NotFoundItem.Person, $"Person with id '{id}' was not found");

    internal static ConflictError ChangedConcurrently() => new(ConflictReason.ChangedConcurrently, "The person was changed by someone else at the same moment, try again");
}
