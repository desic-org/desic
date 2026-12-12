using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Api.Controllers.V1;
using Desic.Application.Common;
using Desic.Application.People.IdentityProvider;
using Desic.Application.Users;
using Desic.Application.Users.Current;
using Desic.Application.Users.Get;
using Desic.Application.Users.Register;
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
    private static readonly ExternalIdentity _identity = new(Issuer: "issuer", Subject: "subject");
    private static readonly IdentityProviderProfile _profile = IdentityProviderProfile.Create("Display Name", null, null, null, null, "a@example.com", true, null, false, null);
    private readonly Mock<IMediator> _mediator = new();

    [Fact]
    public async Task Get_CurrentUser_Status200WithUserAndPermissions()
    {
        // arrange
        var expected = new UserModel { Id = Guid.CreateVersion7(), IsActive = true, PersonId = Guid.CreateVersion7(), DisplayName = "Display Name", Username = "username" };
        _mediator.Setup(x => x.Send(It.Is<GetUserByIdRequest>(r => r.Id == expected.Id), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<UserModel>(expected));
        var controller = NewController(_identity, new CurrentUser(Id: expected.Id, Username: expected.Username, Permissions: new HashSet<string> { "b", "a" }));

        // act
        var result = (await controller.Get(TestContext.Current.CancellationToken)).Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Value.Should().BeOfType<CurrentUserModel>().Which.Permissions.Should().Equal("a", "b");
        result.Value.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task Get_UserNotFound_Status404() // deleted since the request was authorized
    {
        // arrange
        _mediator.Setup(x => x.Send(It.IsAny<GetUserByIdRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<UserModel>(new NotFoundError("not found")));
        var controller = NewController(_identity, new CurrentUser(Id: Guid.CreateVersion7(), Username: "username", Permissions: new HashSet<string>()));

        // act
        var result = (await controller.Get(TestContext.Current.CancellationToken)).Result as ObjectResult;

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
        Setup(new ConflictError("conflict"));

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

    private static Task<ActionResult<UserModel>> Register(MeController controller) => controller.Register(new RegisterUser { Username = "username" }, TestContext.Current.CancellationToken);

    private void Setup(Result<UserModel> result) => _mediator.Setup(x => x.Send(It.IsAny<RegisterUserRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);

    private MeController NewController(ExternalIdentity? identity, CurrentUser? currentUser = null)
    {
        var reader = new Mock<IExternalIdentityReader>();
        reader.Setup(x => x.Read(It.IsAny<ClaimsPrincipal>())).Returns(identity);
        reader.Setup(x => x.ReadProfile(It.IsAny<ClaimsPrincipal>())).Returns(_profile);
        var urlHelper = new Mock<IUrlHelper>();
        urlHelper.Setup(x => x.Action(It.IsAny<UrlActionContext>())).Returns(Location);
        return new MeController(mediator: _mediator.Object, externalIdentityReader: reader.Object, currentUserAccessor: new CurrentUserAccessor { User = currentUser })
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
            Url = urlHelper.Object,
        };
    }
}
