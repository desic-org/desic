using AwesomeAssertions;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.SystemStatuses;
using Desic.Domain.UserAppearances;
using Desic.Domain.UserListPreferences;

namespace Desic.Domain.Tests.Unit.SystemStatuses;

public class SavedWhileReadOnlyTests
{
    // read-only promises that nothing important changes, e.g. while the database is copied to another server, so what is saved then can get lost;
    // only add an entity when it is a choice of a user for themselves that nothing else depends on, and never one that decides access
    [Fact]
    public void ISavedWhileReadOnly_AllTypes_OnlyTheChoicesOfAUserAndTheModeItself()
        => typeof(IAssemblyReference).Assembly.GetTypes().Where(x => x.IsAssignableTo(typeof(ISavedWhileReadOnly)) && !x.IsInterface)
            .Should().BeEquivalentTo([typeof(SystemStatus), typeof(UserAppearance), typeof(UserListPreference)]);
}
