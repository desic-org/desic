using AwesomeAssertions;
using Desic.Domain.EntityTypes;
using Desic.Domain.Labels;
using Desic.Domain.Roles;
using Desic.Domain.SystemStatuses;
using Desic.Infrastructure.Data.TestData.People;
using Desic.Infrastructure.Data.TestData.Users;

namespace Desic.Infrastructure.Tests.Unit.TestData;

public class SeededIdsTests
{
    // new entity types, labels and system roles are included by themselves; add any other fixed id here, like the one of SystemStatus
    [Fact]
    public void SeededIds_All_AreUuidVersion8()
    {
        // arrange
        int[] sequentialIds = [1, TestUsers.PredefinedCount, TestPeople.FirstContactSequentialId, int.MaxValue];
        Guid[] ids =
        [
            .. SystemEntityTypes.AllAsEntities().Select(x => x.Id),
            .. SystemLabels.AllAsEntities().Select(x => x.Id),
            .. SystemRoles.All().Select(x => x.Id),
            SystemStatus.SingleId,
            TestUsers.User01Active.Id,
            .. sequentialIds.Select(TestPeople.GetId),
            .. sequentialIds.Select(TestPeople.GetEmailAddressId),
            .. sequentialIds.Select(TestPeople.GetPhoneNumberId),
        ];

        // assert
        ids.Should().OnlyHaveUniqueItems();
        ids.Should().OnlyContain(x => x.Version == 8 && x.Variant >= 8 && x.Variant <= 0xB);
    }
}
