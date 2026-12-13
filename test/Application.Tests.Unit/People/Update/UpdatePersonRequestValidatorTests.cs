using AwesomeAssertions;
using Desic.Application.People.Update;
using Desic.Application.Users.Current;
using FluentValidation.TestHelper;

namespace Desic.Application.Tests.Unit.People.Update;

public class UpdatePersonRequestValidatorTests
{
    [Fact]
    public void Validate_InvalidDisplayName_ValidationErrorKeyedByModelPropertyName()
    {
        var result = new UpdatePersonRequestValidator().TestValidate(NewRequest(new UpdatePerson { DisplayName = " " }));

        result.ShouldHaveValidationErrorFor(nameof(UpdatePerson.DisplayName)); // keyed as in the request body (not "Model.DisplayName")
    }

    [Fact]
    public void ToString_Values_DoNotContainThePersonalData()
    {
        var model = new UpdatePerson { DisplayName = "Secret Display", GivenName = "Secret Given", FamilyName = "Secret Family", Locale = "xx-SECRET", TimeZone = "Secret/Zone" };

        model.ToString().Should().NotContainAny("Secret").And.Contain("DisplayName = set");
        NewRequest(model).ToString().Should().NotContainAny("Secret"); // as logged by the logging behavior
        new UpdatePerson { DisplayName = "Secret Display" }.ToString().Should().Contain("GivenName = not set");
    }

    private static UpdatePersonRequest NewRequest(UpdatePerson model) => new()
    {
        CurrentUser = new CurrentUser(Id: Guid.CreateVersion7(), Username: "current", Permissions: new HashSet<string>()),
        Id = Guid.CreateVersion7(),
        Model = model,
        Version = Guid.CreateVersion7(),
    };
}
