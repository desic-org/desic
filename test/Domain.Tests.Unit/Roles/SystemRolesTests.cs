using AwesomeAssertions;
using Desic.Domain.Roles;

namespace Desic.Domain.Tests.Unit.Roles;

public class SystemRolesTests
{
    [Fact]
    public void All_HaveUniqueValues()
    {
        var items = SystemRoles.All().ToList();

        items.Select(x => x.Id).Should().OnlyHaveUniqueItems();
        items.Select(x => x.Name.ToUpperInvariant()).Should().OnlyHaveUniqueItems();
        items.Should().Contain(SystemRoles.Administrator);
    }

    [Fact]
    public void IsSystemRole_AdministratorAndOther_OnlyAdministrator()
    {
        SystemRoles.IsSystemRole(SystemRoles.Administrator.Id).Should().BeTrue();
        SystemRoles.IsSystemRole(Guid.CreateVersion7()).Should().BeFalse();
    }
}
