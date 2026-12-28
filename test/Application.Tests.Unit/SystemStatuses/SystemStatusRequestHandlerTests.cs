using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.SystemStatuses;
using Desic.Application.SystemStatuses.Get;
using Desic.Application.SystemStatuses.GetCurrent;
using Desic.Application.SystemStatuses.Update;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.Common.Extensions;
using Desic.Domain.EntityTypes;
using Desic.Domain.Labels;
using Desic.Domain.SystemStatuses;
using EntityFramework.Exceptions.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using Moq;
using Moq.EntityFrameworkCore;

namespace Desic.Application.Tests.Unit.SystemStatuses;

public class SystemStatusRequestHandlerTests() : InMemoryEfCoreDependencyTests<TestApplicationDbContext>(o => new(o))
{
    private const string Message = "Back at 14:00";
    private static readonly CurrentUser _allowed = new(Id: Guid.CreateVersion7(), Username: "allowed", Permissions: new HashSet<string> { Permissions.System.ManageMode });
    private static readonly CurrentUser _notAllowed = new(Id: Guid.CreateVersion7(), Username: "not-allowed", Permissions: Permissions.All.Except([Permissions.System.ManageMode]).ToHashSet());
    private static readonly DateTime _changedOn = new(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc);
    private readonly FakeLogger<UpdateSystemStatusRequestHandler> _logger = new();
    private readonly SystemStatusAccessor _statusAccessor = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Get_NeverChanged_NormalAndWhetherTheCallerCanChangeIt(bool allowed)
    {
        // act
        var result = await Get(allowed ? _allowed : _notAllowed);

        // assert
        result.Value.Should().Be(new SystemStatusModel { Mode = SystemMode.Normal, MinimumMode = SystemMode.Normal, CanChange = allowed });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Get_Changed_WhenAndByWhomOnlyForWhoCanChangeIt(bool allowed)
    {
        // arrange
        await Save(SystemMode.ReadOnly);

        // act
        var result = await Get(allowed ? _allowed : _notAllowed);

        // assert
        result.Value.Should().BeEquivalentTo(new { Mode = SystemMode.ReadOnly, MinimumMode = SystemMode.Normal, Message, CanChange = allowed });
        if (!allowed)
        {
            result.Value.Modified.Should().BeNull();
            return;
        }
        result.Value.Modified.Should().BeEquivalentTo(new { On = _changedOn, By = new { SystemLabels.System.Id, SystemLabels.System.Name, Type = new { SystemEntityTypes.Label.Key, SystemEntityTypes.Label.Name } } });
    }

    [Fact]
    public async Task Get_ConfigurationStricter_ModeAndMessageOfTheConfiguration()
    {
        // arrange
        await Save(SystemMode.ReadOnly);

        // act
        var result = await Get(_allowed, new() { Mode = SystemMode.Down, Message = "of the configuration" });

        // assert
        result.Value.Should().BeEquivalentTo(new { Mode = SystemMode.Down, MinimumMode = SystemMode.Down, Message = "of the configuration", CanChange = true });
        result.Value.Modified!.On.Should().Be(_changedOn); // of the record
    }

    [Theory]
    [InlineData(SystemMode.Normal, SystemMode.ReadOnly)]
    [InlineData(SystemMode.ReadOnly, SystemMode.ReadOnly)]
    [InlineData(SystemMode.Down, SystemMode.Down)]
    [InlineData((SystemMode)3, SystemMode.Down)]
    public async Task GetCurrent_Record_StrictestMode(SystemMode saved, SystemMode expected)
    {
        // arrange
        await Save(saved);

        // act
        var result = await GetCurrent(DbContext, new() { Mode = SystemMode.ReadOnly });

        // assert
        result.Value.Mode.Should().Be(expected);
    }

    [Theory]
    [InlineData(SystemMode.Down)]
    [InlineData((SystemMode)3)]
    public async Task GetCurrent_DownInTheConfiguration_DatabaseNotUsed(SystemMode configured)
    {
        // arrange
        var dbContext = new Mock<IApplicationDbContext>(MockBehavior.Strict); // every use throws

        // act
        var result = await GetCurrent(dbContext.Object, new() { Mode = configured, Message = Message });

        // assert
        result.Value.Should().Be(new CurrentSystemStatus { Mode = SystemMode.Down, MinimumMode = SystemMode.Down, Message = Message });
    }

    [Fact]
    public async Task Update_FirstAndNextChange_OneRecordWithTheLastOne()
    {
        // act
        var first = await Update(new() { Mode = SystemMode.ReadOnly, Message = Message });
        var next = await Update(new() { Mode = SystemMode.Down });

        // assert
        first.Value.Should().BeEquivalentTo(new { Mode = SystemMode.ReadOnly, MinimumMode = SystemMode.Normal, Message, CanChange = true });
        next.Value.Should().BeEquivalentTo(new { Mode = SystemMode.Down, MinimumMode = SystemMode.Normal, Message = (string?)null, CanChange = true });
        (await DbContext.SystemStatuses.ToListAsync(TestContext.Current.CancellationToken)).Should().ContainSingle().Which.Should().BeEquivalentTo(new { Id = SystemStatus.SingleId, Mode = SystemMode.Down, Message = (string?)null });
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("  ", null)]
    [InlineData("\u00A0\u3000", null)] // other spaces
    [InlineData(" with spaces ", " with spaces ")]
    public async Task Update_MessageWithoutText_NoMessage(string? message, string? expected)
    {
        // act
        var result = await Update(new() { Mode = SystemMode.ReadOnly, Message = message });

        // assert
        result.Value.Message.Should().Be(expected);
        (await DbContext.SystemStatuses.SingleAsync(TestContext.Current.CancellationToken)).Message.Should().Be(expected);
    }

    // it is the only history
    [Fact]
    public async Task Update_AnyChange_LoggedAsWarningWithWhoFromAndToAndTheMessage()
    {
        // act
        await Update(new() { Mode = SystemMode.Down, Message = Message });
        await Update(new() { Mode = SystemMode.Normal });

        // assert
        var records = _logger.Collector.GetSnapshot();
        records.Should().HaveCount(2).And.AllSatisfy(x => (x.Level, x.Id.Id).Should().Be((LogLevel.Warning, LogEvents.UpdateSystemStatus)));
        records[0].Message.Should().Be($"User {_allowed.Id} changed the mode of the system from Normal to Down, with the message: {Message}");
        records[1].Message.Should().Be($"User {_allowed.Id} changed the mode of the system from Down to Normal, with the message: (null)");
    }

    [Theory]
    [InlineData(SystemMode.Normal, SystemMode.Normal, SystemMode.Normal, Message)]
    [InlineData(SystemMode.Normal, SystemMode.ReadOnly, SystemMode.ReadOnly, "of the configuration")]
    [InlineData(SystemMode.Down, SystemMode.ReadOnly, SystemMode.Down, Message)]
    public async Task Update_AnyConfiguration_SavedAndTheModeThatCountsForTheRestOfTheRequest(SystemMode mode, SystemMode configured, SystemMode expected, string expectedMessage)
    {
        // arrange
        _statusAccessor.Status = new() { Mode = SystemMode.Down, MinimumMode = configured }; // as at the start of the request

        // act
        var result = await Update(new() { Mode = mode, Message = Message }, options: new() { Mode = configured, Message = "of the configuration" });

        // assert
        (result.Value.Mode, result.Value.MinimumMode, result.Value.Message).Should().Be((expected, configured, expectedMessage));
        _statusAccessor.Status.Should().Be(new CurrentSystemStatus { Mode = expected, MinimumMode = configured, Message = expectedMessage });
        (await DbContext.SystemStatuses.SingleAsync(TestContext.Current.CancellationToken)).Mode.Should().Be(mode);
    }

    // another request saved the first record (unique constraint), or someone removed it (concurrency), after this one looked for it
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Update_ChangedByConcurrentRequestBeforeSaving_ConflictErrorAndNotLogged(bool removed)
    {
        // arrange
        var before = new CurrentSystemStatus { Mode = SystemMode.Normal, MinimumMode = SystemMode.Normal };
        _statusAccessor.Status = before;
        var dbContext = new Mock<IApplicationDbContext>();
        dbContext.Setup(x => x.SystemStatuses).ReturnsDbSet([]);
        dbContext.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(removed ? new DbUpdateConcurrencyException() : new UniqueConstraintException("unique constraint violated"));

        // act
        var result = await Update(new() { Mode = SystemMode.Down }, dbContext: dbContext.Object);

        // assert
        result.Error.Should().BeOfType<ConflictError>().Which.Reason.Should().Be(ConflictReason.ChangedConcurrently);
        _logger.Collector.Count.Should().Be(0);
        _statusAccessor.Status.Should().Be(before);
    }

    #region helpers
    private Task<Result<SystemStatusModel>> Get(CurrentUser caller, SystemStatusOptions? options = null)
        => new GetSystemStatusRequestHandler(DbContext, Options.Create(options ?? new())).Handle(new() { CurrentUser = caller }, TestContext.Current.CancellationToken);

    private static Task<Result<CurrentSystemStatus>> GetCurrent(IApplicationDbContext dbContext, SystemStatusOptions options)
        => new GetCurrentSystemStatusRequestHandler(dbContext, Options.Create(options)).Handle(new(), TestContext.Current.CancellationToken);

    private async Task Save(SystemMode mode)
    {
        var status = new SystemStatus { Id = SystemStatus.SingleId, Mode = mode, Message = Message };
        status.SetCreatedBy(SystemLabels.System, _changedOn.AddDays(-1));
        status.SetModifiedBy(SystemLabels.System, _changedOn);
        DbContext.SystemStatuses.Add(status);
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        DbContext.ClearChangeTracker();
    }

    private async Task<Result<SystemStatusModel>> Update(UpdateSystemStatus status, SystemStatusOptions? options = null, IApplicationDbContext? dbContext = null)
    {
        var handler = new UpdateSystemStatusRequestHandler(_logger, dbContext ?? DbContext, Options.Create(options ?? new()), _statusAccessor);
        var result = await handler.Handle(new() { CurrentUser = _allowed, Model = status }, TestContext.Current.CancellationToken);
        DbContext.ClearChangeTracker(); // every request has its own context
        return result;
    }
    #endregion
}
