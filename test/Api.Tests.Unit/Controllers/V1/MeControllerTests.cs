using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Api.Controllers.V1;
using Desic.Application.Common;
using Desic.Application.People;
using Desic.Application.People.Get;
using Desic.Application.People.IdentityProvider;
using Desic.Application.People.Update;
using Desic.Application.People.UpdateContactDetails;
using Desic.Application.Users;
using Desic.Application.Users.Access;
using Desic.Application.Users.Access.Get;
using Desic.Application.Users.Current;
using Desic.Application.Users.Register;
using Desic.Application.Users.SuggestUsername;
using DispatchR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Moq;
using System.Security.Claims;

namespace Desic.Api.Tests.Unit.Controllers.V1;

public class MeControllerTests
{
    private const string Location = "/location";
    private const string PreferredUsername = "Preferred@example.com";
    private static readonly ExternalIdentity _identity = new(Issuer: "issuer", Subject: "subject");
    private static readonly IdentityProviderProfile _profile = IdentityProviderProfile.Create("Display Name", null, null, null, null, "a@example.com", true, null, false, null);
    private readonly Mock<IMediator> _mediator = new();

    [Fact]
    public async Task Get_CurrentUser_Status200WithDetails()
    {
        // arrange
        var currentUser = new CurrentUser(Id: Guid.CreateVersion7(), Username: "username", Permissions: new HashSet<string> { "a" });
        var expected = new CurrentUserModel { Id = currentUser.Id, IsActive = true, PersonId = Guid.CreateVersion7(), Username = "username", Permissions = ["a"], Preferences = new() { Lists = [] }, Locale = "nl-NL", TimeZone = "Europe/Amsterdam" };
        _mediator.Setup(x => x.Send(It.Is<GetCurrentUserDetailsRequest>(r => r.CurrentUser == currentUser), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<CurrentUserModel>(expected));
        var controller = NewController(_identity, currentUser);

        // act
        var result = (await controller.Get(TestContext.Current.CancellationToken)).Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Value.Should().BeSameAs(expected);
    }

    [Fact]
    public async Task Get_UserNotFound_Status404() // deleted since the request was authorized
    {
        // arrange
        _mediator.Setup(x => x.Send(It.IsAny<GetCurrentUserDetailsRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<CurrentUserModel>(new NotFoundError(NotFoundItem.User, "not found")));
        var controller = NewController(_identity, new CurrentUser(Id: Guid.CreateVersion7(), Username: "username", Permissions: new HashSet<string>()));

        // act
        var result = (await controller.Get(TestContext.Current.CancellationToken)).Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task GetAccess_CurrentUser_Status200WithAccessOfThatUser()
    {
        // arrange
        var currentUser = new CurrentUser(Id: Guid.CreateVersion7(), Username: "username", Permissions: new HashSet<string>());
        var expected = new UserAccessModel { DirectPermissions = [], Permissions = ["a"], Roles = [], Username = "username" };
        _mediator.Setup(x => x.Send(It.Is<GetUserAccessRequest>(r => r.UserId == currentUser.Id), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<UserAccessModel>(expected));
        var controller = NewController(_identity, currentUser);

        // act
        var result = (await controller.GetAccess(TestContext.Current.CancellationToken)).Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Value.Should().BeSameAs(expected);
    }

    [Fact]
    public async Task GetAccess_UserNotFound_Status404() // deleted since the request was authorized
    {
        // arrange
        _mediator.Setup(x => x.Send(It.IsAny<GetUserAccessRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<UserAccessModel>(new NotFoundError(NotFoundItem.User, "not found")));
        var controller = NewController(_identity, new CurrentUser(Id: Guid.CreateVersion7(), Username: "username", Permissions: new HashSet<string>()));

        // act
        var result = (await controller.GetAccess(TestContext.Current.CancellationToken)).Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task Register_Success_Status201WithUserAndHeaders()
    {
        // arrange
        var expected = new UserModel { Id = Guid.CreateVersion7(), IsActive = true, PersonId = Guid.CreateVersion7(), DisplayName = "Display Name", Username = "username" };
        Setup(expected);
        var controller = NewController(_identity);

        // act
        var result = (await Register(controller)).Result as CreatedResult;

        // assert
        result.Should().NotBeNull();
        result.Location.Should().Be(Location);
        result.Value.Should().Be(expected);
        controller.HttpContext.Response.Headers[Headers.Keys.EntityId].ToString().Should().Be(expected.Id.ToString());
        _mediator.Verify(x => x.Send(It.Is<RegisterUserRequest>(r => r.Identity == _identity && r.Profile == _profile), It.IsAny<CancellationToken>()), Times.Once());
    }

    [Fact]
    public async Task Register_Failure_Status409()
    {
        // arrange
        Setup(new ConflictError(ConflictReason.AlreadyRegistered, "conflict"));

        // act
        var result = (await Register(NewController(_identity))).Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(409);
    }

    [Fact]
    public async Task Register_TokenDoesNotIdentifyLogin_Status403AndRequestNotSent()
    {
        // act
        var result = (await Register(NewController(identity: null))).Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(403);
        _mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SuggestUsername_TokenIdentifiesLogin_Status200WithSuggestionFromItsValues()
    {
        // arrange
        var expected = new SuggestUsernameResult { Username = "preferred" };
        _mediator.Setup(x => x.Send(It.Is<SuggestUsernameRequest>(r => r.PreferredUsername == PreferredUsername && r.Profile == _profile), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<SuggestUsernameResult>(expected));

        // act
        var result = (await NewController(_identity).SuggestUsername(TestContext.Current.CancellationToken)).Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Value.Should().BeSameAs(expected);
    }

    [Fact]
    public async Task SuggestUsername_TokenDoesNotIdentifyLogin_Status403AndRequestNotSent()
    {
        // act
        var result = (await NewController(identity: null).SuggestUsername(TestContext.Current.CancellationToken)).Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(403);
        _mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetPerson_PersonExists_Status200WithETagAndOwnPersonIdSent()
    {
        // arrange
        var user = NewUser();
        var expected = NewPerson(user.PersonId);
        _mediator.Setup(x => x.Send(It.Is<GetPersonByIdRequest>(r => r.Id == user.PersonId && r.CurrentUser == user), It.IsAny<CancellationToken>())).ReturnsAsync(expected);
        var controller = NewController(_identity, user);

        // act
        var result = (await controller.GetPerson(TestContext.Current.CancellationToken)).Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Value.Should().BeSameAs(expected);
        controller.HttpContext.Response.Headers.ETag.ToString().Should().Be($"\"{expected.Version}\"");
    }

    [Fact]
    public async Task GetPerson_PersonNotFound_Status404()
    {
        // arrange
        _mediator.Setup(x => x.Send(It.IsAny<GetPersonByIdRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new NotFoundError(NotFoundItem.User, "not found"));

        // act
        var result = (await NewController(_identity, NewUser()).GetPerson(TestContext.Current.CancellationToken)).Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task UpdatePerson_ValidRequest_Status200WithETagAndOwnPersonIdAndVersionSent()
    {
        // arrange
        var user = NewUser();
        var version = Guid.CreateVersion7();
        var model = new UpdatePerson { DisplayName = "New" };
        var expected = NewPerson(user.PersonId);
        _mediator.Setup(x => x.Send(It.Is<UpdatePersonRequest>(r => r.Id == user.PersonId && r.CurrentUser == user && r.Model == model && r.Version == version), It.IsAny<CancellationToken>())).ReturnsAsync(expected);
        var controller = NewController(_identity, user);

        // act
        var result = (await controller.UpdatePerson(model, $"\"{version}\"", TestContext.Current.CancellationToken)).Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Value.Should().BeSameAs(expected);
        controller.HttpContext.Response.Headers.ETag.ToString().Should().Be($"\"{expected.Version}\"");
    }

    [Fact]
    public async Task UpdatePerson_IfMatchMissing_Status428AndNothingSent()
    {
        // act
        var result = (await NewController(_identity, NewUser()).UpdatePerson(new UpdatePerson { DisplayName = "New" }, null, TestContext.Current.CancellationToken)).Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(428);
        _mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UpdateContactDetails_ValidRequest_Status200WithETagAndOwnPersonIdAndVersionSent()
    {
        // arrange
        var user = NewUser();
        var version = Guid.CreateVersion7();
        var model = new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [] };
        var expected = NewPerson(user.PersonId);
        _mediator.Setup(x => x.Send(It.Is<UpdateContactDetailsRequest>(r => r.PersonId == user.PersonId && r.CurrentUser == user && r.Model == model && r.Version == version), It.IsAny<CancellationToken>())).ReturnsAsync(expected);
        var controller = NewController(_identity, user);

        // act
        var result = (await controller.UpdateContactDetails(model, $"\"{version}\"", TestContext.Current.CancellationToken)).Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Value.Should().BeSameAs(expected);
        controller.HttpContext.Response.Headers.ETag.ToString().Should().Be($"\"{expected.Version}\"");
    }

    [Fact]
    public async Task UpdateContactDetails_IfMatchMissing_Status428AndNothingSent()
    {
        // act
        var result = (await NewController(_identity, NewUser()).UpdateContactDetails(new UpdateContactDetails { EmailAddresses = [], PhoneNumbers = [] }, null, TestContext.Current.CancellationToken)).Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(428);
        _mediator.VerifyNoOtherCalls();
    }

    private static CurrentUser NewUser() => new(Id: Guid.CreateVersion7(), Username: "username", Permissions: new HashSet<string>()) { PersonId = Guid.CreateVersion7() };

    private static PersonModel NewPerson(Guid id) => new() { Id = id, DisplayNameSource = default, GivenNameSource = default, FamilyNameSource = default, LocaleSource = default, TimeZoneSource = default, Version = Guid.CreateVersion7() };

    private static Task<ActionResult<UserModel>> Register(MeController controller) => controller.Register(new RegisterUser { Username = "username" }, TestContext.Current.CancellationToken);

    private void Setup(Result<UserModel> result) => _mediator.Setup(x => x.Send(It.IsAny<RegisterUserRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);

    private MeController NewController(ExternalIdentity? identity, CurrentUser? currentUser = null)
    {
        var reader = new Mock<IExternalIdentityReader>();
        reader.Setup(x => x.Read(It.IsAny<ClaimsPrincipal>())).Returns(identity);
        reader.Setup(x => x.ReadProfile(It.IsAny<ClaimsPrincipal>())).Returns(_profile);
        reader.Setup(x => x.ReadPreferredUsername(It.IsAny<ClaimsPrincipal>())).Returns(PreferredUsername);
        var urlHelper = new Mock<IUrlHelper>();
        urlHelper.Setup(x => x.Action(It.IsAny<UrlActionContext>())).Returns(Location);
        return new MeController(mediator: _mediator.Object, externalIdentityReader: reader.Object, currentUserAccessor: new CurrentUserAccessor { User = currentUser })
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
            Url = urlHelper.Object,
        };
    }
}
