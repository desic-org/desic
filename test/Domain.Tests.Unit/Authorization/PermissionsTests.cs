using AwesomeAssertions;
using Desic.Domain.Authorization;
using System.Reflection;

namespace Desic.Domain.Tests.Unit.Authorization;

public class PermissionsTests
{
    private static readonly List<string> _constants = typeof(Permissions).GetNestedTypes()
        .SelectMany(x => x.GetFields(BindingFlags.Public | BindingFlags.Static))
        .Select(x => (string)x.GetRawConstantValue()!)
        .ToList();

    [Fact]
    public void All_ContainsEveryConstantOnce()
    {
        _constants.Should().NotBeEmpty().And.OnlyHaveUniqueItems();
        Permissions.All.Should().BeEquivalentTo(_constants);
    }

    [Fact]
    public void All_HaveValidFormat()
    {
        Permissions.All.Should().AllSatisfy(x =>
        {
            x.Should().MatchRegex(@"^[a-z]+(-[a-z]+)*\.[a-z]+(-[a-z]+)*$"); // e.g. entity-types.read
            x.Length.Should().BeLessThanOrEqualTo(Permissions.MaxLength);
        });
    }

    [Fact]
    public void Descriptions_AreNotEmptyAndDifferent() => Permissions.Descriptions.Values.Should().OnlyHaveUniqueItems().And.NotContain(x => string.IsNullOrWhiteSpace(x));
}
