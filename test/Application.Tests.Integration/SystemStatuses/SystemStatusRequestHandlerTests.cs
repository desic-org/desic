using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.SystemStatuses;
using Desic.Application.SystemStatuses.Get;
using Desic.Application.SystemStatuses.GetCurrent;
using Desic.Application.SystemStatuses.Update;
using Desic.Application.Users.Current;
using Desic.Domain.Authorization;
using Desic.Domain.Labels;
using Desic.Domain.SystemStatuses;
using Desic.Infrastructure.Data;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.SystemStatuses;

public class SystemStatusRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    private static readonly CurrentUser _caller = new(Id: Guid.CreateVersion7(), Username: "caller", Permissions: new HashSet<string> { Permissions.System.ManageMode });

    [Fact]
    public async Task Send_EveryModeFromEveryMode_SavedAndRead()
    {
        // arrange
        await using (var scope = ServiceProvider.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().SystemStatuses.ExecuteDeleteAsync(TestContext.Current.CancellationToken); // as when it was never changed
        }
        (await Get()).Should().BeEquivalentTo(new { Mode = SystemMode.Normal, Message = (string?)null });

        foreach (var from in Enum.GetValues<SystemMode>())
        {
            foreach (var to in Enum.GetValues<SystemMode>())
            {
                foreach (var (mode, message) in new[] { (from, null), (to, $"from {from} to {to} é日本😀\"'") })
                {
                    // act
                    var start = DateTime.UtcNow;
                    var updated = await Update(mode, message);

                    // assert
                    updated.Value.Should().BeEquivalentTo(new { Mode = mode, Message = message, MinimumMode = SystemMode.Normal, CanChange = true });
                    updated.Value.Modified!.By.Id.Should().Be(SystemLabels.System.Id); // there is no user in this test
                    updated.Value.Modified.On.Should().BeOnOrAfter(start.AddSeconds(-1)); // also when neither the mode nor the message changed
                    (await Get()).Should().BeEquivalentTo(updated.Value);
                    (await GetCurrent()).Should().BeEquivalentTo(new { Mode = mode, Message = message });
                }
            }
        }
    }

    // the last one counts, also when it wants what it read, which someone else has changed since then
    [Theory]
    [InlineData(SystemMode.Normal, null)]
    [InlineData(SystemMode.ReadOnly, "same")]
    public async Task Update_SameAsWhatWasReadButChangedSince_LastOneCounts(SystemMode mode, string? message)
    {
        // arrange
        (await Update(mode, message)).IsSuccess.Should().BeTrue();
        await using var scope = ServiceProvider.CreateAsyncScope();
        var read = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().SystemStatuses.AsTracking().SingleAsync(TestContext.Current.CancellationToken); // the use case below gets this one, with these values
        (await Update(SystemMode.Down, "by someone else")).IsSuccess.Should().BeTrue();
        read.Mode.Should().Be(mode);

        // act
        var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new UpdateSystemStatusRequest { CurrentUser = _caller, Model = new() { Mode = mode, Message = message } }, TestContext.Current.CancellationToken);

        // assert
        result.IsSuccess.Should().BeTrue();
        (await GetCurrent()).Should().BeEquivalentTo(new { Mode = mode, Message = message });
    }

    [Fact]
    public async Task Update_InvalidMessage_ValidationErrorAndNothingChanged()
    {
        // arrange
        await Update(SystemMode.ReadOnly, "valid");

        // act
        var result = await Update(SystemMode.Normal, "two\nlines");

        // assert
        result.Error.Should().BeOfType<ValidationError>().Which.Failures.Should().ContainSingle().Which.Key.Should().Be("Message");
        (await GetCurrent()).Should().BeEquivalentTo(new { Mode = SystemMode.ReadOnly, Message = "valid" });
    }

    private async Task<SystemStatusModel> Get() => (await Send(x => x.Send(new GetSystemStatusRequest { CurrentUser = _caller }, TestContext.Current.CancellationToken))).Value;

    private async Task<CurrentSystemStatus> GetCurrent() => (await Send(x => x.Send(new GetCurrentSystemStatusRequest(), TestContext.Current.CancellationToken))).Value;

    private Task<Result<SystemStatusModel>> Update(SystemMode mode, string? message)
        => Send(x => x.Send(new UpdateSystemStatusRequest { CurrentUser = _caller, Model = new() { Mode = mode, Message = message } }, TestContext.Current.CancellationToken));

    private async Task<T> Send<T>(Func<IMediator, Task<T>> send)
    {
        await using var scope = ServiceProvider.CreateAsyncScope(); // every request has its own
        return await send(scope.ServiceProvider.GetRequiredService<IMediator>());
    }
}
