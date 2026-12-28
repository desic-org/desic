using AwesomeAssertions;
using Desic.Application.Labels;
using Desic.Domain.EntityTypes;
using Desic.Domain.Labels;
using Desic.Shared.Extensions;

namespace Desic.Application.Tests.Unit.Labels;

public class LabelModelTests
{
    [Fact]
    public void Constructor_WithEntity_AllPropertiesMapped()
    {
        var entity = new Label
        {
            Id = 1.ToGuid(),
            CreatedById = 2.ToGuid(),
            CreatedByName = "creator",
            CreatedByTypeId = SystemEntityTypes.Process.Id,
            CreatedOn = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            ModifiedById = 3.ToGuid(),
            ModifiedByName = "modifier",
            ModifiedByTypeId = SystemEntityTypes.User.Id,
            ModifiedOn = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc),
            Name = "name",
        };

        new LabelModel(entity).Should().BeEquivalentTo(new LabelModel
        {
            Id = 1.ToGuid(),
            Created = new() { By = new() { Id = 2.ToGuid(), Name = "creator", Type = new() { Key = "proc", Name = "Process" } }, On = entity.CreatedOn },
            Modified = new() { By = new() { Id = 3.ToGuid(), Name = "modifier", Type = new() { Key = "user", Name = "User" } }, On = entity.ModifiedOn },
            Name = "name",
        });
    }
}
