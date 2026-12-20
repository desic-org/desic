using AwesomeAssertions;
using Desic.Application.Common.Validators;
using Desic.Application.Users;
using Desic.Shared.Extensions;

namespace Desic.Application.Tests.Unit.Common.Validators;

public class ModifiableFilterValidatorTests
{
    private readonly ModifiableFilterValidator _validator = new();

    public static TheoryData<UsersFilter> ValidFilters => new(
        new UsersFilter(),
        new UsersFilter { Id = Ids(50), CreatedById = Ids(50), ModifiedById = Ids(50), CreatedByTypeKey = ["user", "proc"], ModifiedByTypeKey = ["USER"] },
        new UsersFilter { CreatedByTypeKey = Keys(50), ModifiedByTypeKey = Keys(50) },
        new UsersFilter { CreatedOnMin = DateTime.UnixEpoch.AddDays(1), CreatedOnMax = DateTime.UnixEpoch }); // nothing can match, which isn't an error

    public static TheoryData<string, UsersFilter> InvalidFilters => new()
    {
        { "Id", new() { Id = Ids(51) } },
        { "Id", new() { Id = [] } },
        { "CreatedById", new() { CreatedById = Ids(51) } },
        { "CreatedById", new() { CreatedById = [] } },
        { "ModifiedById", new() { ModifiedById = Ids(51) } },
        { "CreatedByTypeKey", new() { CreatedByTypeKey = ["user", "usr"] } },
        { "CreatedByTypeKey", new() { CreatedByTypeKey = [null!] } },
        { "CreatedByTypeKey", new() { CreatedByTypeKey = [" user"] } },
        { "CreatedByTypeKey", new() { CreatedByTypeKey = Keys(51) } },
        { "ModifiedByTypeKey", new() { ModifiedByTypeKey = Keys(51) } },
        { "ModifiedByTypeKey", new() { ModifiedByTypeKey = [] } },
        { "ModifiedByTypeKey", new() { ModifiedByTypeKey = ["User type"] } },
    };

    [Theory, MemberData(nameof(ValidFilters))]
    public void Validate_Valid_NoErrors(UsersFilter filter) => _validator.Validate(filter).IsValid.Should().BeTrue();

    [Theory, MemberData(nameof(InvalidFilters))]
    public void Validate_Invalid_OneErrorForTheFilter(string property, UsersFilter filter)
        => _validator.Validate(filter).Errors.Should().ContainSingle().Which.PropertyName.Should().Be(property);

    private static List<string> Keys(int count) => [.. Enumerable.Repeat("user", count)];

    private static List<Guid> Ids(int count) => [.. Enumerable.Range(1, count).Select(x => x.ToGuid())];
}
