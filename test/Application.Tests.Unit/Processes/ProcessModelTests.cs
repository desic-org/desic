using AwesomeAssertions;
using Desic.Application.Processes;
using Desic.Domain.EntityTypes;
using Desic.Domain.Processes;
using Desic.Shared.Extensions;

namespace Desic.Application.Tests.Unit.Processes;

public class ProcessModelTests
{
    private static readonly DateTime _on = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Constructor_WithEntity_AllPropertiesMapped()
    {
        var entity = new Process
        {
            Id = 1.ToGuid(),
            CompletedOn = _on.AddDays(3),
            CreatedById = 2.ToGuid(),
            CreatedByName = "creator",
            CreatedByTypeId = SystemEntityTypes.Label.Id,
            CreatedOn = _on,
            FailedOn = _on.AddDays(4),
            Message = "message",
            ModifiedById = 3.ToGuid(),
            ModifiedByName = "modifier",
            ModifiedByTypeId = SystemEntityTypes.User.Id,
            ModifiedOn = _on.AddDays(1),
            Name = "name",
            StartedOn = _on.AddDays(2),
        };

        new ProcessModel(entity).Should().BeEquivalentTo(new ProcessModel
        {
            Id = 1.ToGuid(),
            CompletedOn = _on.AddDays(3),
            Created = new() { By = new() { Id = 2.ToGuid(), Name = "creator", Type = new() { Key = "labl", Name = "Label" } }, On = _on },
            EndedOn = _on.AddDays(4),
            FailedOn = _on.AddDays(4),
            Message = "message",
            Modified = new() { By = new() { Id = 3.ToGuid(), Name = "modifier", Type = new() { Key = "user", Name = "User" } }, On = _on.AddDays(1) },
            Name = "name",
            StartedOn = _on.AddDays(2),
            Status = ProcessStatus.Failed,
        });
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData(3, null, 3)]
    [InlineData(null, 4, 4)]
    [InlineData(3, 4, 4)] // the date of the failure counts first, as in the status
    [InlineData(4, 3, 3)]
    public void EndedOn_DatesOfTheEnd_FailureFirst(int? completedAfter, int? failedAfter, int? expectedAfter)
        => new ProcessModel(new Process { CompletedOn = On(completedAfter), FailedOn = On(failedAfter), Name = "name", StartedOn = _on }).EndedOn.Should().Be(On(expectedAfter));

    private static DateTime? On(int? days) => days is { } x ? _on.AddDays(x) : null;
}
