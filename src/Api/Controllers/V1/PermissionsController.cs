using Desic.Api.Common;
using Desic.Application.Authorization;
using Desic.Domain.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Desic.Api.Controllers.V1;

// the permissions that can be given to roles and users
[Route("v1/[controller]")]
public class PermissionsController : ApiControllerBase
{
    private static readonly ListPermissionsResult _result = new()
    {
        Items = [.. Permissions.Descriptions.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => new PermissionModel { Description = x.Value, Key = x.Key })]
    };

    // all of them are returned because they are defined in code and there are few
    [HttpGet]
    [RequirePermission(Permissions.Roles.Read)]
    [ProducesResponseType(typeof(ListPermissionsResult), StatusCodes.Status200OK)]
    public ActionResult<ListPermissionsResult> List() => Ok(_result);
}
