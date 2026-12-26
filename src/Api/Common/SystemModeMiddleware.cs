using Desic.Application.SystemStatuses;
using Desic.Application.SystemStatuses.GetCurrent;
using Desic.Domain.SystemStatuses;
using DispatchR;
using Microsoft.AspNetCore.Authorization;

namespace Desic.Api.Common;

// the action also works while the system is down; it still needs the database, to look up the user
[AttributeUsage(AttributeTargets.Method)]
internal sealed class AllowWhileDownAttribute : Attribute
{
}

// refuses every request while the system is down, and adds the mode of the system to every answer, so that clients notice a change without asking for it
// has to be between authentication and authorization: the latter looks up the user in the database, which can be unavailable while the system is down
// while it is read-only, saving is what is refused (see SystemModeInterceptor in Infrastructure)
internal sealed class SystemModeMiddleware(RequestDelegate next)
{
    private readonly RequestDelegate _next = next;

    public async Task InvokeAsync(HttpContext httpContext, IMediator mediator, IProblemDetailsService problemDetailsService, SystemStatusAccessor statusAccessor)
    {
        // someone who isn't signed in learns nothing about the mode: they get a 401, or the endpoint is open to everyone, such as the health checks
        var metadata = httpContext.GetEndpoint()?.Metadata;
        if (httpContext.User.Identity?.IsAuthenticated != true || metadata?.GetMetadata<IAllowAnonymous>() != null)
        {
            await _next(httpContext);
            return;
        }

        var status = (await mediator.Send(new GetCurrentSystemStatusRequest(), httpContext.RequestAborted)).Value;
        statusAccessor.Status = status;
        httpContext.Response.OnStarting(() =>
        {
            httpContext.Response.Headers[Headers.Keys.SystemMode] = statusAccessor.Status.Mode.ToString(); // not the one above, since this request can change the mode
            return Task.CompletedTask;
        });

        if (status.Mode == SystemMode.Down && metadata?.GetMetadata<AllowWhileDownAttribute>() == null)
        {
            var problem = SystemModeProblems.Create(httpContext, status.Mode, status.Message);
            httpContext.Response.StatusCode = problem.Status!.Value;
            await problemDetailsService.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem });
            return;
        }

        await _next(httpContext);
    }
}
