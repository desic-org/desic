using Desic.Api.Common;
using Desic.Api.Common.Extensions;
using Desic.Api.Dtos;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Net.Http.Headers;
using System.Diagnostics.CodeAnalysis;

namespace Desic.Api.Controllers.V1;

[ApiController]
// the largest valid body is far smaller; an action that needs more sets its own attribute
[RequestSizeLimit(ApiControllerBase.MaxRequestBodySize)]
// responses any action can return (authentication is required by default, see AuthenticationExtensions); inherited by every action (and so listed in the OpenAPI document)
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class ApiControllerBase : ControllerBase
{
    internal const long MaxRequestBodySize = 100 * 1024;

    // of the option of a single item; lists have it in their filter (SoftDeletableFilter)
    protected const string DeletedDescription = "Whether you also get the item when it is deleted. With `Exclude`, the default, a deleted item is a 404. With `Include` you get the item, deleted or not. With `Only`, an item that is not deleted is a 404. `Include` and `Only` need an extra permission, e.g. `users.read-deleted` for users. Without it, the answer is a 403, whether or not the item exists.";

    // success: 200 OK with the value; failure: the matching problem response (see Problem(Error))
    protected ActionResult<T> ToActionResult<T>(Result<T> result) =>
        result.Match<ActionResult<T>>(onSuccess: r => Ok(r), onFailure: e => Problem(e));

    // success: 204 No Content; failure: the matching problem response (see Problem(Error))
    protected ActionResult ToNoContentResult(Result<Success> result) =>
        result.Match<ActionResult>(onSuccess: _ => NoContent(), onFailure: Problem);

    protected ActionResult Problem(Error error)
    {
        if (error is ValidationError v)
        {
            // passed as model state so the framework creates the problem details, as for its own validation errors (which adds the type and trace id)
            var modelState = new ModelStateDictionary(maxAllowedErrors: int.MaxValue);
            foreach (var (key, messages) in v.Failures)
            {
                foreach (var message in messages) modelState.AddModelError(key, message);
            }
            return ValidationProblem(statusCode: StatusCodes.Status400BadRequest, modelStateDictionary: modelState);
        }
        var statusCode = error switch
        {
            ConflictError => StatusCodes.Status409Conflict,
            NotFoundError => StatusCodes.Status404NotFound,
            PermissionRequiredError => StatusCodes.Status403Forbidden,
            VersionMismatchError => StatusCodes.Status412PreconditionFailed,
            _ => StatusCodes.Status400BadRequest,
        };
        var type = error is PermissionRequiredError ? ProblemTypes.PermissionRequired : null; // null: the default for the status code
        return Problem(statusCode: statusCode, detail: error.Message, type: type);
    }

    // the version the client's changes are based on, from the ETag it received (see Headers.AddResponseHeaderETag)
    // required, so that clients can't overwrite someone else's change by forgetting the header; "*" (any version) is not supported for the same reason
    protected bool TryReadIfMatch(string? ifMatchHeaderValue, out Guid version, [NotNullWhen(false)] out ObjectResult? problemResult)
    {
        version = Guid.Empty;
        problemResult = null;
        if (string.IsNullOrWhiteSpace(ifMatchHeaderValue))
        {
            problemResult = Problem(
                statusCode: StatusCodes.Status428PreconditionRequired,
                title: "Precondition Required", // the framework has no default title and type for this status code
                type: "https://tools.ietf.org/html/rfc6585#section-3",
                detail: $"The {Headers.Keys.IfMatch} header is required, its value should be the {Headers.Keys.ETag} received when retrieving the item");
        }
        // weak ones (W/"...") are accepted even though the standard says they never match: proxies that compress responses can turn the ETag into a weak one (e.g. nginx)
        else if (!EntityTagHeaderValue.TryParse(ifMatchHeaderValue, out var etag) || !Guid.TryParse(etag.Tag.AsSpan().Trim('"'), out version))
        {
            problemResult = Problem(statusCode: StatusCodes.Status400BadRequest, detail: $"The {Headers.Keys.IfMatch} header should be the {Headers.Keys.ETag} received when retrieving the item (including the quotes)");
        }
        return problemResult == null;
    }

    protected OrderingMethod<T>? ConvertOrderingMethod<T>(OrderingMethodFromQuery<T> orderingMethodFromQuery, out ObjectResult? problemResult, ILogger? logger = null, EventId logEventId = default) where T : struct, Enum
    {
        problemResult = null;
        if (!orderingMethodFromQuery.TryConvertToOrderingMethod(out var result))
        {
            const string message = $"There are more {nameof(OrderingMethodFromQuery<>.Asc)} values than {nameof(OrderingMethodFromQuery<>.OrderBy)} values";
            logger?.LogInformation(logEventId, message);
            problemResult = Problem(statusCode: 400, detail: message);
            return null;
        }
        return result;
    }
}
