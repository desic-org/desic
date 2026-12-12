using Desic.Application.Common;

namespace Desic.Application.People;

internal static class PersonErrors
{
    internal static NotFoundError NotFound(Guid id) => new($"Person with id '{id}' was not found");

    internal static ConflictError ChangedConcurrently() => new("The person was changed by someone else at the same moment, try again");
}
