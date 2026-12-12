using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Moq;

namespace Desic.Api.Tests.Unit.Common;

public class GlobalExceptionHandlerTests
{
    private readonly Mock<IProblemDetailsService> _problemDetailsService = new();
    private readonly FakeLogger<GlobalExceptionHandler> _logger = new();
    private ProblemDetailsContext? _capturedContext;
    private const string EnvironmentNameNotDevelopment = "NotDevelopment";

    public GlobalExceptionHandlerTests()
    {
        _problemDetailsService
            .Setup(x => x.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Callback<ProblemDetailsContext>(c => _capturedContext = c)
            .ReturnsAsync(true);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TryHandleAsync_AnyEnvironment_SetsStatus500AndWritesProblemDetailsWithTraceId(bool isDevelopment)
    {
        // arrange
        var handler = NewHandler(environmentName: isDevelopment ? Environments.Development : EnvironmentNameNotDevelopment);
        var httpContext = new DefaultHttpContext { TraceIdentifier = "trace-123" };
        var exception = new InvalidOperationException("boom");

        // act
        var handled = await handler.TryHandleAsync(httpContext, exception, TestContext.Current.CancellationToken);

        // assert
        handled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        _capturedContext.Should().NotBeNull();
        _capturedContext.ProblemDetails.Status.Should().Be(StatusCodes.Status500InternalServerError);
        _capturedContext.ProblemDetails.Title.Should().NotBeNullOrEmpty();
        _capturedContext.ProblemDetails.Extensions.Should().ContainKey(GlobalExceptionHandler.ExtensionTraceIdKey);
        _capturedContext.ProblemDetails.Extensions[GlobalExceptionHandler.ExtensionTraceIdKey].Should().NotBeNull();
    }

    [Fact]
    public async Task TryHandleAsync_NotDevelopment_DoesNotLeakExceptionDetails()
    {
        // arrange
        var handler = NewHandler(environmentName: EnvironmentNameNotDevelopment);
        var httpContext = new DefaultHttpContext();
        var exception = new InvalidOperationException("sensitive details");

        // act
        await handler.TryHandleAsync(httpContext, exception, TestContext.Current.CancellationToken);

        // assert
        _capturedContext!.ProblemDetails.Detail.Should().Be(GlobalExceptionHandler.GenericDetail); // most importantly this is not the exception message above
        _capturedContext.ProblemDetails.Extensions.Should().NotContainKey(GlobalExceptionHandler.ExtensionExceptionTypeKey);
    }

    [Fact]
    public async Task TryHandleAsync_Development_IncludesExceptionDetails()
    {
        // arrange
        var handler = NewHandler(environmentName: Environments.Development);
        var httpContext = new DefaultHttpContext();
        var exception = new InvalidOperationException("dev details");

        // act
        await handler.TryHandleAsync(httpContext, exception, TestContext.Current.CancellationToken);

        // assert
        _capturedContext!.ProblemDetails.Detail.Should().Be(exception.Message);
        _capturedContext.ProblemDetails.Extensions.Should().ContainKey(GlobalExceptionHandler.ExtensionExceptionTypeKey);
        _capturedContext.ProblemDetails.Extensions[GlobalExceptionHandler.ExtensionExceptionTypeKey].Should().Be(typeof(InvalidOperationException).FullName);
    }

    [Fact]
    public async Task TryHandleAsync_RequestRejectedByTheServer_UsesItsStatusAndMessage()
    {
        // arrange
        var handler = NewHandler(environmentName: EnvironmentNameNotDevelopment);
        var httpContext = new DefaultHttpContext { TraceIdentifier = "trace-123" };
        var exception = new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge);

        // act
        var handled = await handler.TryHandleAsync(httpContext, exception, TestContext.Current.CancellationToken);

        // assert
        handled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status413PayloadTooLarge);
        _capturedContext!.ProblemDetails.Status.Should().Be(StatusCodes.Status413PayloadTooLarge);
        _capturedContext.ProblemDetails.Detail.Should().Be(exception.Message);
        _capturedContext.ProblemDetails.Extensions.Should().ContainKey(GlobalExceptionHandler.ExtensionTraceIdKey);
        var record = _logger.Collector.GetSnapshot().Should().ContainSingle().Which;
        record.Level.Should().Be(LogLevel.Information);
        record.Id.Id.Should().Be(LogEvents.RequestRejected);
        record.Message.Should().Contain("413").And.Contain(exception.Message);
    }

    [Fact]
    public async Task TryHandleAsync_RequestCancelled_Status499WithoutBodyOrError()
    {
        // arrange
        var handler = NewHandler(environmentName: EnvironmentNameNotDevelopment);
        var httpContext = new DefaultHttpContext { RequestAborted = new CancellationToken(canceled: true) };
        var exception = new InvalidOperationException("transient failure", new InvalidOperationException("Operation cancelled by user.")); // like EF Core wraps the SqlException of a cancelled query

        // act
        var handled = await handler.TryHandleAsync(httpContext, exception, httpContext.RequestAborted);

        // assert
        handled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status499ClientClosedRequest);
        _capturedContext.Should().BeNull();
        var record = _logger.Collector.GetSnapshot().Should().ContainSingle().Which;
        record.Level.Should().Be(LogLevel.Information);
        record.Id.Id.Should().Be(LogEvents.RequestCancelled);
        record.Exception.Should().Be(exception);
    }

    private GlobalExceptionHandler NewHandler(string environmentName)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(x => x.EnvironmentName).Returns(environmentName);
        return new GlobalExceptionHandler(
            logger: _logger,
            environment: environment.Object,
            problemDetailsService: _problemDetailsService.Object);
    }
}
