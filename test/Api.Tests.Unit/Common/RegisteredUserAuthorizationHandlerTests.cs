using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.Common;
using Desic.Application.People.IdentityProvider;
using Desic.Application.People.SyncFromLogin;
using Desic.Application.SystemStatuses;
using Desic.Application.Users.Current;
using Desic.Domain.SystemStatuses;
using DispatchR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using Moq;
using System.Security.Claims;

namespace Desic.Api.Tests.Unit.Common;

public class RegisteredUserAuthorizationHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);
    private const string Permission = "permission.x";
    private readonly Mock<IMediator> _mediator = new();
    private readonly FakeLogger<RegisteredUserAuthorizationHandler> _logger = new();
    private readonly CurrentUserAccessor _accessor = new();
    private readonly SystemStatusAccessor _statusAccessor = new();
    private readonly CurrentUser _user = new(Guid.CreateVersion7(), "username", new HashSet<string>()) { PersonId = Guid.CreateVersion7(), LoginId = Guid.CreateVersion7() };

    public RegisteredUserAuthorizationHandlerTests()
    {
        _mediator.Setup(x => x.Send(It.IsAny<GetCurrentUserRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<CurrentUser>(_user));
        _mediator.Setup(x => x.Send(It.IsAny<SyncPersonFromLoginRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<Success>(new Success()));
    }

    [Fact]
    public async Task HandleAsync_ProfileDiffers_SyncSentForTheCurrentUserAndRequirementSucceeds()
    {
        // arrange
        var requirement = new RegisteredUserRequirement();

        // act
        var context = await Handle(requirement, Claims(new Claim("name", "Ann Smith"), new Claim("iat", Seconds(Now.AddMinutes(-1)))));

        // assert
        context.HasSucceeded.Should().BeTrue();
        _mediator.Verify(x => x.Send(It.Is<SyncPersonFromLoginRequest>(r => r.CurrentUser == _user && r.Profile.DisplayName == "Ann Smith" && r.Profile.TokenIssuedOn == Now.UtcDateTime.AddMinutes(-1)), It.IsAny<CancellationToken>()), Times.Once());
        _accessor.User.Should().Be(_user);
    }

    [Fact]
    public async Task HandleAsync_ProfileAlreadyApplied_NoSync()
    {
        // arrange
        var profile = IdentityProviderProfile.Create("Ann Smith", null, null, null, null, null, false, null, false, null);
        _mediator.Setup(x => x.Send(It.IsAny<GetCurrentUserRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<CurrentUser>(_user with { LoginProfileHash = profile.Hash }));

        // act
        var context = await Handle(new RegisteredUserRequirement(), Claims(new Claim("name", "Ann Smith")));

        // assert
        context.HasSucceeded.Should().BeTrue();
        _mediator.Verify(x => x.Send(It.IsAny<SyncPersonFromLoginRequest>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    [Theory]
    [InlineData("99999999999999")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("future")] // now + 1 hour, set in the test
    public async Task HandleAsync_InvalidIssuedAt_TreatedAsNoneAndNoError(string issuedAt)
    {
        // arrange
        if (issuedAt == "future") issuedAt = Seconds(Now.AddHours(1));

        // act
        var context = await Handle(new RegisteredUserRequirement(), Claims(new Claim("name", "Ann Smith"), new Claim("iat", issuedAt)));

        // assert
        context.HasSucceeded.Should().BeTrue();
        _mediator.Verify(x => x.Send(It.Is<SyncPersonFromLoginRequest>(r => r.Profile.TokenIssuedOn == null), It.IsAny<CancellationToken>()), Times.Once());
        _logger.Collector.GetSnapshot().Should().NotContain(x => x.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task HandleAsync_SyncThrows_RequirementStillSucceedsAndErrorLoggedWithIdsOnly()
    {
        // arrange
        _mediator.Setup(x => x.Send(It.IsAny<SyncPersonFromLoginRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));

        // act
        var context = await Handle(new RegisteredUserRequirement(), Claims(new Claim("name", "Ann Smith")));

        // assert
        context.HasSucceeded.Should().BeTrue();
        context.HasFailed.Should().BeFalse();
        var record = _logger.Collector.GetSnapshot().Should().ContainSingle(x => x.Level == LogLevel.Error).Which;
        record.Exception.Should().BeOfType<InvalidOperationException>();
        record.Message.Should().Contain(_user.Id.ToString()).And.Contain(_user.LoginId.ToString()).And.NotContain("Ann");
    }

    [Theory]
    [InlineData(SystemMode.Normal, true)]
    [InlineData(SystemMode.ReadOnly, false)]
    [InlineData(SystemMode.Down, false)]
    public async Task HandleAsync_AnyMode_SyncOnlyWhenNormalAndRequirementSucceeds(SystemMode mode, bool expected)
    {
        // arrange
        _statusAccessor.Status = new() { Mode = mode, MinimumMode = SystemMode.Normal };

        // act
        var context = await Handle(new RegisteredUserRequirement(), Claims(new Claim("name", "Ann Smith")));

        // assert
        context.HasSucceeded.Should().BeTrue();
        _mediator.Verify(x => x.Send(It.IsAny<SyncPersonFromLoginRequest>(), It.IsAny<CancellationToken>()), Times.Exactly(expected ? 1 : 0));
    }

    [Fact]
    public async Task HandleAsync_SyncNotAllowedByTheMode_RequirementStillSucceedsAndNothingLogged()
    {
        // arrange
        _mediator.Setup(x => x.Send(It.IsAny<SyncPersonFromLoginRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new SystemModeException(SystemMode.ReadOnly, null));

        // act
        var context = await Handle(new RegisteredUserRequirement(), Claims(new Claim("name", "Ann Smith")));

        // assert
        context.HasSucceeded.Should().BeTrue();
        _logger.Collector.Count.Should().Be(0);
    }

    [Fact]
    public async Task HandleAsync_SyncThrowsAndPermissionMissing_PermissionStillRequired()
    {
        // arrange
        _mediator.Setup(x => x.Send(It.IsAny<SyncPersonFromLoginRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));

        // act
        var context = await Handle(new PermissionRequirement(Permission), Claims(new Claim("name", "Ann Smith")));

        // assert
        context.HasSucceeded.Should().BeFalse();
        context.HasFailed.Should().BeTrue();
        context.FailureReasons.OfType<ProblemAuthorizationFailureReason>().Should().ContainSingle().Which.ProblemType.Should().Be(ProblemTypes.PermissionRequired);
    }

    [Fact]
    public async Task HandleAsync_SyncFailsWithResult_WarningAndSameOutcomes()
    {
        // arrange
        _mediator.Setup(x => x.Send(It.IsAny<SyncPersonFromLoginRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<Success>(new ConflictError(ConflictReason.ChangedConcurrently, "conflict")));

        // act
        var registered = await Handle(new RegisteredUserRequirement(), Claims(new Claim("name", "Ann Smith")));
        var permission = await Handle(new PermissionRequirement(Permission), Claims(new Claim("name", "Ann Smith")));

        // assert
        registered.HasSucceeded.Should().BeTrue();
        permission.HasFailed.Should().BeTrue();
        _logger.Collector.GetSnapshot().Should().HaveCount(2).And.OnlyContain(x => x.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task HandleAsync_SyncCancelled_OperationCanceledExceptionPropagates()
    {
        // arrange
        _mediator.Setup(x => x.Send(It.IsAny<SyncPersonFromLoginRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException());

        // act
        var act = () => Handle(new RegisteredUserRequirement(), Claims(new Claim("name", "Ann Smith")));

        // assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        _logger.Collector.GetSnapshot().Should().BeEmpty();
    }

    [Fact]
    public async Task HandleAsync_SyncThrowsAfterRequestCancelled_ExceptionPropagatesAndNothingLogged()
    {
        // arrange
        _mediator.Setup(x => x.Send(It.IsAny<SyncPersonFromLoginRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("boom"));
        var httpContext = new DefaultHttpContext { RequestAborted = new CancellationToken(canceled: true) };

        // act
        var act = () => Handle(new RegisteredUserRequirement(), Claims(new Claim("name", "Ann Smith")), httpContext);

        // assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        _logger.Collector.GetSnapshot().Should().BeEmpty();
    }

    private static string Seconds(DateTimeOffset value) => value.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static ClaimsPrincipal Claims(params Claim[] profileClaims)
        => new(new ClaimsIdentity([new Claim("iss", "https://issuer.test/"), new Claim("sub", "subject"), .. profileClaims], authenticationType: "Bearer"));

    private async Task<AuthorizationHandlerContext> Handle(IAuthorizationRequirement requirement, ClaimsPrincipal principal, HttpContext? httpContext = null)
    {
        var reader = new ExternalIdentityReader(Options.Create(new ExternalIdentityOptions()), new FixedTimeProvider(Now));
        var handler = new RegisteredUserAuthorizationHandler(_logger, _mediator.Object, reader, _accessor, _statusAccessor);
        var context = new AuthorizationHandlerContext([requirement], principal, resource: httpContext);
        await handler.HandleAsync(context);
        return context;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
