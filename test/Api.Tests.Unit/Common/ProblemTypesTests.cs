using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Application.Authorization;
using Desic.Application.Common;
using Desic.Application.Users.Current;

namespace Desic.Api.Tests.Unit.Common;

public class ProblemTypesTests
{
    // written out, because programs of others depend on these values
    [Fact]
    public void Get_ConflictError_TypeOfReason()
        => Enum.GetValues<ConflictReason>().ToDictionary(x => x, x => ProblemTypes.Get(new ConflictError(x, "message"))).Should().Equal(new Dictionary<ConflictReason, string?>
        {
            [ConflictReason.AlreadyRegistered] = "urn:problem-type:already-registered",
            [ConflictReason.ChangedConcurrently] = "urn:problem-type:changed-concurrently",
            [ConflictReason.LastAdministrator] = "urn:problem-type:last-administrator",
            [ConflictReason.PersonHasUser] = "urn:problem-type:person-has-user",
            [ConflictReason.RoleInUse] = "urn:problem-type:role-in-use",
            [ConflictReason.RoleNameExists] = "urn:problem-type:role-name-exists",
            [ConflictReason.SystemRole] = "urn:problem-type:system-role",
            [ConflictReason.UsernameExists] = "urn:problem-type:username-exists",
        });

    [Fact]
    public void Get_NotFoundError_TypeOfItem()
        => Enum.GetValues<NotFoundItem>().ToDictionary(x => x, x => ProblemTypes.Get(new NotFoundError(x, "message"))).Should().Equal(new Dictionary<NotFoundItem, string?>
        {
            [NotFoundItem.EntityType] = "urn:problem-type:entity-type-not-found",
            [NotFoundItem.Label] = "urn:problem-type:label-not-found",
            [NotFoundItem.Permission] = "urn:problem-type:permission-not-found",
            [NotFoundItem.Person] = "urn:problem-type:person-not-found",
            [NotFoundItem.Process] = "urn:problem-type:process-not-found",
            [NotFoundItem.Role] = "urn:problem-type:role-not-found",
            [NotFoundItem.User] = "urn:problem-type:user-not-found",
        });

    [Fact]
    public void Get_ErrorAboutTheCaller_TypeOfError()
    {
        ProblemTypes.Get(new PermissionRequiredError("message")).Should().Be("urn:problem-type:permission-required");
        ProblemTypes.Get(new UserNotActiveError()).Should().Be("urn:problem-type:user-not-active");
    }

    [Fact]
    public void Get_OtherError_Null() => ProblemTypes.Get(new VersionMismatchError()).Should().BeNull(); // the framework then uses the default of the status code
}
