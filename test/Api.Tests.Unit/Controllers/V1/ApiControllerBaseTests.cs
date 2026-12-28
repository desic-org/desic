using AwesomeAssertions;
using Desic.Api.Controllers.V1;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Users.Current;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Desic.Api.Tests.Unit.Controllers.V1;

public class ApiControllerBaseTests
{
    [Fact]
    public void Problem_ConflictError_Status409Conflict()
    {
        // arrange
        var error = new ConflictError(ConflictReason.ChangedConcurrently, "conflict");

        // act
        var result = InvokeProblem(error);

        // assert
        result.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        result.Value.Should().BeOfType<ProblemDetails>().Which.Type.Should().Be("urn:problem-type:changed-concurrently");
    }

    [Fact]
    public void Problem_NotFoundError_Status404NotFound()
    {
        // arrange
        var error = new NotFoundError(NotFoundItem.User, "not found");

        // act
        var result = InvokeProblem(error);

        // assert
        result.StatusCode.Should().Be(StatusCodes.Status404NotFound);
        result.Value.Should().BeOfType<ProblemDetails>().Which.Type.Should().Be("urn:problem-type:user-not-found");
    }

    [Fact]
    public void Problem_VersionMismatchError_Status412PreconditionFailed()
        => InvokeProblem(new VersionMismatchError()).StatusCode.Should().Be(StatusCodes.Status412PreconditionFailed);

    // the caller can be refused while the request is handled, with the same answers as before that (RegisteredUserAuthorization)
    [Fact]
    public void Problem_ErrorAboutTheCaller_Status403ForbiddenWithType()
    {
        foreach (var (error, type) in new (Error, string)[] { (new PermissionRequiredError("message"), "urn:problem-type:permission-required"), (new UserNotActiveError(), "urn:problem-type:user-not-active") })
        {
            var result = InvokeProblem(error);
            result.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
            result.Value.Should().BeOfType<ProblemDetails>().Which.Type.Should().Be(type);
        }
    }

    [Theory]
    [InlineData("\"0193a0b4-6f00-7000-8000-000000000001\"")]
    [InlineData("W/\"0193a0b4-6f00-7000-8000-000000000001\"")] // changed by a proxy that compresses responses
    public void TryReadIfMatch_ETag_VersionRead(string value)
    {
        // act
        var (version, problem) = new TestApiController().InvokeTryReadIfMatch(value);

        // assert
        version.Should().Be(new Guid("0193a0b4-6f00-7000-8000-000000000001"));
        problem.Should().BeNull();
    }

    [Theory]
    [InlineData(null, StatusCodes.Status428PreconditionRequired)]
    [InlineData("", StatusCodes.Status428PreconditionRequired)]
    [InlineData("*", StatusCodes.Status400BadRequest)]
    [InlineData("\"\"", StatusCodes.Status400BadRequest)]
    [InlineData("\"unknown\"", StatusCodes.Status400BadRequest)]
    [InlineData("0193a0b4-6f00-7000-8000-000000000001", StatusCodes.Status400BadRequest)] // no quotes
    [InlineData("\"0193a0b4-6f00-7000-8000-000000000001\", \"0193a0b4-6f00-7000-8000-000000000002\"", StatusCodes.Status400BadRequest)]
    public void TryReadIfMatch_MissingOrInvalid_Problem(string? value, int expectedStatusCode)
        => new TestApiController().InvokeTryReadIfMatch(value).Problem!.StatusCode.Should().Be(expectedStatusCode);

    [Fact]
    public void Problem_GenericError_Status400BadRequest()
    {
        // arrange
        var error = new Error("bad request");

        // act
        var result = InvokeProblem(error);

        // assert
        result.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public void Problem_ValidationError_Status400WithValidationProblemDetails()
    {
        // arrange
        var error = new ValidationError([new ValidationFailure("Property1", "message 1"), new ValidationFailure("Property1", "message 2"), new ValidationFailure("Property2", "message 3")]);

        // act
        var result = InvokeProblem(error);

        // assert
        result.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        result.Value.Should().BeOfType<ValidationProblemDetails>().Which.Errors.Should().BeEquivalentTo(error.Failures);
    }

    private static ObjectResult InvokeProblem(Error error) => (ObjectResult)new TestApiController().InvokeBaseProblem(error);

    // exposes the protected methods so they can be exercised directly
    private sealed class TestApiController : ApiControllerBase
    {
        public ActionResult InvokeBaseProblem(Error error) => Problem(error);
        public (Guid Version, ObjectResult? Problem) InvokeTryReadIfMatch(string? value) => TryReadIfMatch(value, out var version, out var problem) ? (version, null) : (version, problem);
    }
}
