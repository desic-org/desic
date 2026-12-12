using AwesomeAssertions;
using Desic.Application.Common.Models;
using Desic.Application.People;
using Desic.Domain.People;

namespace Desic.Application.Tests.Unit.People;

public class PeopleOrdererTests
{
    private static readonly DateTime _on = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Person[] _people =
    [
        new() { Id = new Guid("00000000-0000-0000-0000-000000000001"), CreatedOn = _on.AddDays(2), DisplayName = "B", GivenName = "Y", FamilyName = "N" },
        new() { Id = new Guid("00000000-0000-0000-0000-000000000002"), CreatedOn = _on.AddDays(1), DisplayName = "C", GivenName = "X", FamilyName = "M" },
        new() { Id = new Guid("00000000-0000-0000-0000-000000000003"), CreatedOn = _on, DisplayName = "A", GivenName = "Z", FamilyName = "O" },
    ];

    [Theory]
    [InlineData(PeopleOrderingProperty.CreatedOn, 3, 2, 1)]
    [InlineData(PeopleOrderingProperty.DisplayName, 3, 1, 2)]
    [InlineData(PeopleOrderingProperty.FamilyName, 2, 1, 3)]
    [InlineData(PeopleOrderingProperty.GivenName, 2, 1, 3)]
    [InlineData(PeopleOrderingProperty.Id, 1, 2, 3)]
    public void ApplyOrderingMethod_EveryProperty_OrdersByIt(PeopleOrderingProperty property, params int[] expected)
    {
        var ordered = new PeopleOrderer().ApplyOrderingMethod(_people.AsQueryable(), new OrderingMethod<PeopleOrderingProperty> { OrderBy = [new() { Property = property }] });

        ordered.Select(x => (int)x.Id.ToByteArray()[15]).Should().Equal(expected);
    }

    [Fact]
    public void ApplyOrderingMethod_EveryEnumValue_IsMapped()
    {
        foreach (var property in Enum.GetValues<PeopleOrderingProperty>())
        {
            var act = () => new PeopleOrderer().ApplyOrderingMethod(_people.AsQueryable(), new OrderingMethod<PeopleOrderingProperty> { OrderBy = [new() { Property = property }] }).ToList();
            act.Should().NotThrow(because: property.ToString());
        }
    }
}
