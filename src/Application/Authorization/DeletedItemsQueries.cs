using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Models;
using Desic.Application.Users.Current;
using Desic.Domain.Common.Entities;
using Microsoft.Extensions.Logging;

namespace Desic.Application.Authorization;

internal static class DeletedItemsQueries
{
    // the only way for a use case to return soft deleted items: the check of the permission and the query that ignores the soft delete filter can't be separated (only what was deleted together with an item that was found this way is read without it, see GetPersonByIdRequestHandler)
    // the filter is then ignored in the whole query, also for the other tables it reads, so never use the result in a query that decides access
    // in the same query only read a record that can't be deleted without the item (the person of a user); of anything that can also be removed earlier (e.g. an email address of a person or a role of a user) the removed ones would show up, also for an item that isn't deleted: read that in its own query, or leave the removed ones out with DeletedOn == null
    internal static Result<IQueryable<T>> WithDeleted<T>(this IQueryable<T> source, DeletedItems deleted, CurrentUser currentUser, string permission, ILogger logger, EventId logEventId, Guid? id = null) where T : SoftDeletableEntity
    {
        if (deleted == DeletedItems.Exclude) return new(source);

        var entityType = typeof(T).Name;
        if (!currentUser.HasPermission(permission))
        {
            logger.LogInformation(logEventId, "User {CurrentUserId} may not read deleted {EntityType} records ({Deleted}, id: {EntityId})", currentUser.Id, entityType, deleted, id);
            return new(new PermissionRequiredError($"This requires the permission '{permission}'"));
        }

        logger.LogInformation(logEventId, "User {CurrentUserId} reads deleted {EntityType} records ({Deleted}, id: {EntityId})", currentUser.Id, entityType, deleted, id);
        var result = source.IgnoreSoftDeleteFilter();
        return new(deleted == DeletedItems.Only ? result.Where(x => x.DeletedOn != null) : result);
    }
}
