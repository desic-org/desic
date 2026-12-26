using Desic.Domain.SystemStatuses;
using Microsoft.AspNetCore.Mvc;

namespace Desic.Api.Common;

// the answer to a request that the mode of the system doesn't allow
internal static class SystemModeProblems
{
    // message: what the users see about the mode; left out for someone who isn't signed in
    internal static ProblemDetails Create(HttpContext httpContext, SystemMode mode, string? message)
    {
        var detail = httpContext.User.Identity?.IsAuthenticated == true ? message : null;
        // read-only is not a 503, which .NET's standard way to repeat failed requests would send again, and not a 409, which clients can show as an error of a value that was entered
        // Retry-After is left out, since nobody knows when it works again
        return mode == SystemMode.ReadOnly
            ? new() { Status = StatusCodes.Status403Forbidden, Type = ProblemTypes.ReadOnly, Title = "The system is read-only, so nothing can be changed at the moment.", Detail = detail }
            : new() { Status = StatusCodes.Status503ServiceUnavailable, Type = ProblemTypes.Down, Title = "The system is down for maintenance.", Detail = detail };
    }
}
