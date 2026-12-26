using Desic.Application.Common;
using Desic.Application.SystemStatuses;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace Desic.Api.Common;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IHostEnvironment environment, IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger = logger;
    private readonly IHostEnvironment _environment = environment;
    private readonly IProblemDetailsService _problemDetailsService = problemDetailsService;

    internal const string ExtensionExceptionTypeKey = "exceptionType";
    internal const string ExtensionTraceIdKey = "traceId";
    internal const string GenericDetail = "An unexpected error occurred while processing the request.";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is BadHttpRequestException badRequest)
        {
            // the server rejected the request itself (e.g. a body over the size limit, 413): a client error with a message meant for the client, not an unhandled exception
            _logger.LogInformation(LogEvents.RequestRejected, "Request {RequestMethod} {RequestPath} rejected with status {StatusCode}: {Reason}", httpContext.Request.Method, httpContext.Request.Path, badRequest.StatusCode, badRequest.Message);
            httpContext.Response.StatusCode = badRequest.StatusCode;
            return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                Exception = exception,
                ProblemDetails = new ProblemDetails
                {
                    Status = badRequest.StatusCode,
                    Detail = badRequest.Message,
                    Extensions = { [ExtensionTraceIdKey] = Activity.Current?.Id ?? httpContext.TraceIdentifier },
                },
            });
        }

        if (exception is SystemModeException refused)
        {
            // expected, whichever use case it was: nothing was saved
            _logger.LogInformation(LogEvents.RequestRefusedByMode, "Request {RequestMethod} {RequestPath} refused, because the mode of the system is {SystemMode}", httpContext.Request.Method, httpContext.Request.Path, refused.Mode);
            var statusAccessor = httpContext.RequestServices.GetRequiredService<SystemStatusAccessor>();
            if (statusAccessor.Status is { } status) statusAccessor.Status = status with { Mode = refused.Mode, Message = refused.UserMessage }; // for the header of the answer, since the mode can have changed after the start of the request
            var problem = SystemModeProblems.Create(httpContext, refused.Mode, refused.UserMessage);
            httpContext.Response.StatusCode = problem.Status!.Value;
            return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, Exception = exception, ProblemDetails = problem });
        }

        if (httpContext.RequestAborted.IsCancellationRequested)
        {
            // the framework only recognizes OperationCanceledException and IOException, but SqlClient sometimes reports a cancelled query as a SqlException (which EF Core can wrap)
            // nobody receives the response; logged with the exception because it could also be an actual error that happened at the same moment
            _logger.LogInformation(LogEvents.RequestCancelled, exception, "Request {RequestMethod} {RequestPath} was cancelled by the client", httpContext.Request.Method, httpContext.Request.Path);
            httpContext.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        _logger.LogError(LogEvents.UnhandledException, exception, "Unhandled exception processing {RequestMethod} {RequestPath}", httpContext.Request.Method, httpContext.Request.Path);

        var isDevelopment = _environment.IsDevelopment();

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Detail = isDevelopment ? exception.Message : GenericDetail,
        };

        problemDetails.Extensions[ExtensionTraceIdKey] = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        if (isDevelopment)
        {
            problemDetails.Extensions[ExtensionExceptionTypeKey] = exception.GetType().FullName;
        }

        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problemDetails,
        });
    }
}
