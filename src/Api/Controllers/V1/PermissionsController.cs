using Desic.Api.Common;
using Desic.Application.Authorization;
using Desic.Domain.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace Desic.Api.Controllers.V1;

// the permissions that can be given to roles and users
[Description("Everything that a user can be allowed to do. Users get permissions from their roles, and can also get them directly.")]
[Route("v1/[controller]")]
public class PermissionsController : ApiControllerBase
{
    private static readonly ListPermissionsResult _result = new()
    {
        Items = [.. Permissions.Descriptions.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => new PermissionModel { Description = x.Value, Key = x.Key })]
    };

    // all of them are returned because they are defined in code and there are few
    /// <summary>Get all permissions</summary>
    /// <remarks>
    /// The answer always has all permissions, in order of their key, so there are no pages and no <c>totalCount</c>.
    /// </remarks>
    [HttpGet]
    [RequirePermission(Permissions.Roles.Read)]
    [ProducesResponseType(typeof(ListPermissionsResult), StatusCodes.Status200OK)]
    public ActionResult<ListPermissionsResult> List() => Ok(_result);
}
