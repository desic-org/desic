using Desic.Application.People.SyncFromLogin;
using Desic.Application.SystemStatuses;
using Desic.Application.Users.Current;
using Desic.Domain.SystemStatuses;
using DispatchR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;

namespace Desic.Api.Common;

// the access token's login must be linked to a user that is neither disabled nor deleted
internal sealed class RegisteredUserRequirement : IAuthorizationRequirement
{
}

// the calling user must have the permission (which implies RegisteredUserRequirement)
internal sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

// handles both requirements because permissions can only be checked once the user is known (the order of separate handlers would matter)
internal sealed class RegisteredUserAuthorizationHandler(ILogger<RegisteredUserAuthorizationHandler> logger, IMediator mediator, IExternalIdentityReader externalIdentityReader, CurrentUserAccessor currentUserAccessor, SystemStatusAccessor systemStatusAccessor) : IAuthorizationHandler
{
    private readonly ILogger<RegisteredUserAuthorizationHandler> _logger = logger;
    private readonly IMediator _mediator = mediator;
    private readonly IExternalIdentityReader _externalIdentityReader = externalIdentityReader;
    private readonly CurrentUserAccessor _currentUserAccessor = currentUserAccessor;
    private readonly SystemStatusAccessor _systemStatusAccessor = systemStatusAccessor;

    public async Task HandleAsync(AuthorizationHandlerContext context)
    {
        var requirements = context.PendingRequirements.Where(x => x is RegisteredUserRequirement or PermissionRequirement).ToList();
        if (requirements.Count == 0) return;

        if (context.User.Identity?.IsAuthenticated != true) return; // results in a 401

        var identity = _externalIdentityReader.Read(context.User);
        if (identity == null)
        {
            context.Fail(new ProblemAuthorizationFailureReason(this, "The access token does not identify a user"));
            return;
        }

        var cancellationToken = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        var result = await _mediator.Send(new GetCurrentUserRequest { Identity = identity }, cancellationToken);
        if (result.IsFailure)
        {
            var problemType = result.Error switch
            {
                UserNotRegisteredError => ProblemTypes.UserNotRegistered,
                UserNotActiveError => ProblemTypes.UserNotActive,
                _ => null,
            };
            context.Fail(new ProblemAuthorizationFailureReason(this, result.Error.Message, problemType));
            return;
        }

        var user = result.Value;
        _currentUserAccessor.User = user;
        if (_systemStatusAccessor.Status is null or { Mode: SystemMode.Normal }) await SyncPersonAsync(context, user, cancellationToken); // otherwise the first request after the mode is normal again does it
        foreach (var requirement in requirements)
        {
            if (requirement is PermissionRequirement { Permission: var permission } && !user.HasPermission(permission))
            {
                context.Fail(new ProblemAuthorizationFailureReason(this, $"This requires the permission '{permission}'", ProblemTypes.PermissionRequired));
            }
            else
            {
                context.Succeed(requirement);
            }
        }
    }

    // refreshes the person's values when the token carries different ones and is newer than the one applied last for the login
    // never changes the outcome of the request: a failure is logged (no values) and ignored, and the requirements are checked afterwards regardless
    // only a cancellation propagates, which can be another exception than OperationCanceledException (see GlobalExceptionHandler)
    private async Task SyncPersonAsync(AuthorizationHandlerContext context, CurrentUser user, CancellationToken cancellationToken)
    {
        try
        {
            var profile = _externalIdentityReader.ReadProfile(context.User);
            if (!profile.ShouldReplace(user.LoginProfileHash, user.LoginProfileTokenIssuedOn)) return;

            var result = await _mediator.Send(new SyncPersonFromLoginRequest { CurrentUser = user, Profile = profile }, cancellationToken);
            if (result.IsFailure) _logger.LogWarning("Syncing the person {PersonId} of user {UserId} with login {LoginId} failed: {Error}", user.PersonId, user.Id, user.LoginId, result.Error.Message);
        }
        catch (SystemModeException)
        {
            // not a failure: the mode has changed since the start of this request, see HandleAsync
        }
        catch (Exception ex) when (ex is not OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "Syncing the person {PersonId} of user {UserId} with login {LoginId} failed", user.PersonId, user.Id, user.LoginId);
        }
    }
}

// problem type values clients can rely on to tell responses with the same status code apart
internal static class ProblemTypes
{
    internal const string Down = "urn:problem-type:down"; // 503
    internal const string PermissionRequired = "urn:problem-type:permission-required";
    internal const string ReadOnly = "urn:problem-type:read-only";
    internal const string UserNotActive = "urn:problem-type:user-not-active";
    internal const string UserNotRegistered = "urn:problem-type:user-not-registered"; // the client can register using POST /v1/me
}

internal sealed class ProblemAuthorizationFailureReason(IAuthorizationHandler handler, string message, string? problemType = null) : AuthorizationFailureReason(handler, message)
{
    internal string? ProblemType { get; } = problemType;
}

// writes the reason for a 403 to the response as problem details (the framework's response is empty)
internal sealed class ProblemAuthorizationResultHandler(IProblemDetailsService problemDetailsService) : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new();
    private readonly IProblemDetailsService _problemDetailsService = problemDetailsService;

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        var reason = authorizeResult.Forbidden ? authorizeResult.AuthorizationFailure?.FailureReasons.OfType<ProblemAuthorizationFailureReason>().FirstOrDefault() : null;
        if (reason == null)
        {
            await _defaultHandler.HandleAsync(next, context, policy, authorizeResult);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = StatusCodes.Status403Forbidden, Type = reason.ProblemType, Detail = reason.Message },
        });
    }
}
