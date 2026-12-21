using AwesomeAssertions;
using Desic.Application.Common.Models;
using Desic.Application.Common.Validators;
using Desic.Application.Users;
using Desic.Shared.Extensions;

namespace Desic.Application.Tests.Unit.Common.Validators;

public class SoftDeletableFilterValidatorTests
{
    private readonly SoftDeletableFilterValidator _validator = new();

    public static TheoryData<UsersFilter> ValidFilters => new(
        new UsersFilter(),
        new UsersFilter { Deleted = DeletedItems.Include },
        new UsersFilter { Deleted = DeletedItems.Include, DeletedById = [1.ToGuid()], DeletedByTypeKey = ["USER"], DeletedOnMin = DateTime.UnixEpoch, DeletedOnMax = DateTime.UnixEpoch },
        new UsersFilter { Deleted = DeletedItems.Only, DeletedById = [1.ToGuid()], DeletedByTypeKey = ["user", "proc"], DeletedOnMin = DateTime.UnixEpoch, DeletedOnMax = DateTime.UnixEpoch });

    public static TheoryData<string, UsersFilter> InvalidFilters => new()
    {
        { "DeletedById", new() { DeletedById = [1.ToGuid()] } },
        { "DeletedByTypeKey", new() { DeletedByTypeKey = ["user"] } },
        { "DeletedOnMax", new() { DeletedOnMax = DateTime.UnixEpoch } },
        { "DeletedOnMin", new() { DeletedOnMin = DateTime.UnixEpoch } },
        { "DeletedById", new() { Deleted = DeletedItems.Only, DeletedById = [] } },
        { "DeletedByTypeKey", new() { Deleted = DeletedItems.Include, DeletedByTypeKey = ["usr"] } },
        { "ModifiedByTypeKey", new() { ModifiedByTypeKey = ["usr"] } }, // the rules of the class below it
    };

    [Theory, MemberData(nameof(ValidFilters))]
    public void Validate_Valid_NoErrors(UsersFilter filter) => _validator.Validate(filter).IsValid.Should().BeTrue();

    [Theory, MemberData(nameof(InvalidFilters))]
    public void Validate_Invalid_OneErrorForTheFilter(string property, UsersFilter filter)
        => _validator.Validate(filter).Errors.Should().ContainSingle().Which.PropertyName.Should().Be(property);

    [Fact]
    public void Validate_FilterWithoutOption_MessageSaysWhatIsMissing()
        => _validator.Validate(new UsersFilter { DeletedOnMin = DateTime.UnixEpoch }).Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Deleted On Min can only be used with Deleted=Include or Deleted=Only");
}
