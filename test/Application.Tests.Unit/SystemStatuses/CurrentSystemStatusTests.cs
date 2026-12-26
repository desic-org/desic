using AwesomeAssertions;
using Desic.Application.SystemStatuses;
using Desic.Domain.SystemStatuses;

namespace Desic.Application.Tests.Unit.SystemStatuses;

public class CurrentSystemStatusTests
{
    private const string MessageOfRecord = "of the record";
    private const string MessageOfConfiguration = "of the configuration";
    private const SystemMode UnknownMode = (SystemMode)3;
    private const SystemMode NegativeMode = (SystemMode)(-1);

    [Theory]
    [InlineData(null, SystemMode.Normal, SystemMode.Normal, MessageOfConfiguration)]
    [InlineData(null, SystemMode.ReadOnly, SystemMode.ReadOnly, MessageOfConfiguration)]
    [InlineData(null, SystemMode.Down, SystemMode.Down, MessageOfConfiguration)]
    [InlineData(null, UnknownMode, SystemMode.Down, MessageOfConfiguration)]
    [InlineData(null, NegativeMode, SystemMode.Down, MessageOfConfiguration)]
    [InlineData(SystemMode.Normal, SystemMode.Normal, SystemMode.Normal, MessageOfRecord)]
    [InlineData(SystemMode.Normal, SystemMode.ReadOnly, SystemMode.ReadOnly, MessageOfConfiguration)]
    [InlineData(SystemMode.Normal, SystemMode.Down, SystemMode.Down, MessageOfConfiguration)]
    [InlineData(SystemMode.Normal, UnknownMode, SystemMode.Down, MessageOfConfiguration)]
    [InlineData(SystemMode.Normal, NegativeMode, SystemMode.Down, MessageOfConfiguration)]
    [InlineData(SystemMode.ReadOnly, SystemMode.Normal, SystemMode.ReadOnly, MessageOfRecord)]
    [InlineData(SystemMode.ReadOnly, SystemMode.ReadOnly, SystemMode.ReadOnly, MessageOfRecord)]
    [InlineData(SystemMode.ReadOnly, SystemMode.Down, SystemMode.Down, MessageOfConfiguration)]
    [InlineData(SystemMode.ReadOnly, UnknownMode, SystemMode.Down, MessageOfConfiguration)]
    [InlineData(SystemMode.ReadOnly, NegativeMode, SystemMode.Down, MessageOfConfiguration)]
    [InlineData(SystemMode.Down, SystemMode.Normal, SystemMode.Down, MessageOfRecord)]
    [InlineData(SystemMode.Down, SystemMode.ReadOnly, SystemMode.Down, MessageOfRecord)]
    [InlineData(SystemMode.Down, SystemMode.Down, SystemMode.Down, MessageOfConfiguration)] // the same as without the database
    [InlineData(SystemMode.Down, UnknownMode, SystemMode.Down, MessageOfConfiguration)]
    [InlineData(SystemMode.Down, NegativeMode, SystemMode.Down, MessageOfConfiguration)]
    [InlineData(UnknownMode, SystemMode.Normal, SystemMode.Down, MessageOfRecord)]
    [InlineData(UnknownMode, SystemMode.ReadOnly, SystemMode.Down, MessageOfRecord)]
    [InlineData(UnknownMode, SystemMode.Down, SystemMode.Down, MessageOfConfiguration)]
    [InlineData(NegativeMode, SystemMode.Normal, SystemMode.Down, MessageOfRecord)]
    [InlineData(NegativeMode, SystemMode.ReadOnly, SystemMode.Down, MessageOfRecord)]
    [InlineData(NegativeMode, SystemMode.Down, SystemMode.Down, MessageOfConfiguration)]
    public void Create_RecordAndConfiguration_StrictestModeWithItsMessage(SystemMode? record, SystemMode configuration, SystemMode expected, string expectedMessage)
    {
        var status = record == null ? null : new SystemStatus { Id = SystemStatus.SingleId, Mode = record.Value, Message = MessageOfRecord };

        var result = CurrentSystemStatus.Create(status, new SystemStatusOptions { Mode = configuration, Message = MessageOfConfiguration });

        (result.Mode, result.Message).Should().Be((expected, expectedMessage));
        result.MinimumMode.Should().Be(configuration is SystemMode.Normal or SystemMode.ReadOnly ? configuration : SystemMode.Down);
    }

    // an empty environment variable is the same as none
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_MessageWithoutText_NoMessage(string message)
    {
        CurrentSystemStatus.Create(new SystemStatus { Id = SystemStatus.SingleId, Mode = SystemMode.ReadOnly, Message = message }, new SystemStatusOptions()).Message.Should().BeNull();
        CurrentSystemStatus.Create(status: null, new SystemStatusOptions { Message = message, Mode = SystemMode.Down }).Message.Should().BeNull();
    }

    [Fact]
    public void Create_NothingStated_Normal()
        => CurrentSystemStatus.Create(status: null, new SystemStatusOptions()).Should().Be(new CurrentSystemStatus { Mode = SystemMode.Normal, MinimumMode = SystemMode.Normal });
}
