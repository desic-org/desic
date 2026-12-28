using AwesomeAssertions;
using Desic.Application.Users.Access.Change;
using Desic.Domain.Authorization;
using Desic.Domain.Roles;
using Desic.Shared.Extensions;
using FluentValidation.TestHelper;

namespace Desic.Application.Tests.Unit.Users.Access.Change;


public class ChangeUserAccessValidatorTests
{
    private readonly ChangeUserAccessValidator _validator = new();

    [Fact]
    public void Validate_NothingOrAllKindsOfChanges_NoValidationErrors()
    {
        _validator.TestValidate(new ChangeUserAccess()).ShouldNotHaveAnyValidationErrors();
        _validator.TestValidate(new ChangeUserAccess
        {
            AddRoleIds = [1.ToGuid(), 2.ToGuid()],
            RemoveRoleIds = [3.ToGuid()],
            AddPermissions = [.. Permissions.All],
            RemovePermissions = ["no-longer.exists", new string('x', Permissions.MaxLength)],
        }).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_100ItemsPerList_NoValidationErrorsAnd101AreOneForTheListOnly()
    {
        _validator.TestValidate(new ChangeUserAccess { AddRoleIds = Ids(1, 100), RemoveRoleIds = Ids(201, 100), RemovePermissions = Keys(100) }).ShouldNotHaveAnyValidationErrors();

        var result = _validator.TestValidate(new ChangeUserAccess { AddRoleIds = Ids(0, 101), RemoveRoleIds = Ids(200, 101), AddPermissions = Keys(101), RemovePermissions = [.. Keys(101).Select(x => x + "x")] });

        result.Errors.Select(x => (x.PropertyName, x.ErrorMessage)).Should().Equal(
            Expected("This list can have at most 100 items", "AddRoleIds", "RemoveRoleIds", "AddPermissions", "RemovePermissions"));
    }

    [Fact]
    public void Validate_RepeatedItems_ValidationErrorKeyedByList()
    {
        var result = _validator.TestValidate(new ChangeUserAccess
        {
            AddRoleIds = [1.ToGuid(), 2.ToGuid(), 1.ToGuid()],
            RemoveRoleIds = [3.ToGuid(), 3.ToGuid()],
            AddPermissions = [Permissions.Users.Read, Permissions.Users.Read],
            RemovePermissions = ["x", "x"],
        });

        result.Errors.Select(x => (x.PropertyName, x.ErrorMessage)).Should().Equal(
            Expected("An item can only be in the list once", "AddRoleIds", "RemoveRoleIds", "AddPermissions", "RemovePermissions"));
    }

    [Fact]
    public void Validate_BothAddedAndRemoved_ValidationErrorKeyedByListToRemove()
    {
        var administrator = SystemRoles.Administrator.Id;
        var result = _validator.TestValidate(new ChangeUserAccess { AddRoleIds = [1.ToGuid(), administrator], RemoveRoleIds = [administrator], AddPermissions = [Permissions.Users.Read], RemovePermissions = [Permissions.Users.Read] });
        result.Errors.Select(x => (x.PropertyName, x.ErrorMessage)).Should().Equal(Expected("An item can't be both added and removed", "RemoveRoleIds", "RemovePermissions"));
    }

    [Fact]
    public void Validate_InvalidItems_ValidationErrorsKeyedByPlace()
    {
        var tooLong = new string('x', Permissions.MaxLength + 1);
        var result = _validator.TestValidate(new ChangeUserAccess { AddRoleIds = [1.ToGuid(), Guid.Empty], RemoveRoleIds = [Guid.Empty], AddPermissions = [Permissions.Users.Read, "Users.Read", "", tooLong], RemovePermissions = [" ", tooLong + "y"] });

        result.Errors.Select(x => x.PropertyName).Should().BeEquivalentTo("AddRoleIds[1]", "RemoveRoleIds[0]", "RemoveRoleIds", "AddPermissions[1]", "AddPermissions[2]", "AddPermissions[3]", "RemovePermissions[0]", "RemovePermissions[1]");
        result.ShouldHaveValidationErrorFor("AddPermissions[1]").WithErrorMessage("The permission 'Users.Read' does not exist"); // compared exactly
        result.Errors.Should().NotContain(x => x.ErrorMessage.Contains(tooLong, StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_NullListsAndItems_ValidationErrorsWithoutException()
    {
        _validator.TestValidate(new ChangeUserAccess { AddRoleIds = null!, RemoveRoleIds = null!, AddPermissions = null!, RemovePermissions = null! })
            .Errors.Select(x => x.PropertyName).Should().Equal("AddRoleIds", "RemoveRoleIds", "AddPermissions", "RemovePermissions");
        _validator.TestValidate(new ChangeUserAccess { AddRoleIds = null!, RemoveRoleIds = [1.ToGuid()], AddPermissions = [null!], RemovePermissions = [null!] })
            .Errors.Select(x => x.PropertyName).Should().BeEquivalentTo("AddRoleIds", "AddPermissions[0]", "RemovePermissions[0]", "RemovePermissions"); // the last one because it is in both
    }

    [Fact]
    public void Validate_Request_KeyedAsInRequestBody()
        => new ChangeUserAccessRequestValidator().TestValidate(new ChangeUserAccessRequest { CurrentUser = TestCallers.Nobody, Model = new ChangeUserAccess { AddPermissions = ["unknown"] }, UserId = 1.ToGuid(), Version = 2.ToGuid() })
            .Errors.Should().ContainSingle().Which.PropertyName.Should().Be("AddPermissions[0]");

    private static IEnumerable<(string, string)> Expected(string message, params string[] names) => names.Select(x => (x, message));
    private static List<Guid> Ids(int start, int count) => [.. Enumerable.Range(start, count).Select(x => (x + 1).ToGuid())];
    private static List<string> Keys(int count) => [.. Enumerable.Range(0, count).Select(x => $"key-{x}")];
}
