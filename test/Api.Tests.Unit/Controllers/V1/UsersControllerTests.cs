using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Api.Controllers.V1;
using Desic.Api.Dtos;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Users;
using Desic.Application.Users.Create;
using Desic.Application.Users.Current;
using Desic.Application.Users.Delete;
using Desic.Application.Users.Disable;
using Desic.Application.Users.Enable;
using Desic.Application.Users.Get;
using Desic.Application.Users.List;
using Desic.Application.Users.Update;
using DispatchR;
using DispatchR.Abstractions.Send;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Desic.Api.Tests.Unit.Controllers.V1;

public class UsersControllerTests
{
    private readonly Guid _id = new("00000000-0000-0000-0000-000000000001");
    private readonly ILogger<UsersController> _logger = NullLogger<UsersController>.Instance;
    private readonly Guid _version = new("00000000-0000-0000-0000-00000000000a");
    private readonly CurrentUser _currentUser = new(Id: Guid.CreateVersion7(), Username: "current", Permissions: new HashSet<string>());
    private readonly Mock<IMediator> _mediator = new();

    [Fact]
    public async Task List_ValidRequest_Status200AndExpectedRequestSent()
    {
        // arrange
        var filter = new UsersFilter { IsActive = true };
        var pagination = new Pagination { Count = 5, StartIndex = 10 };
        var expected = new ListUsersResult { Items = [], StartIndex = 10 };
        ListUsersRequest? sent = null;
        _mediator.Setup(x => x.Send(It.IsAny<ListUsersRequest>(), It.IsAny<CancellationToken>())).Callback((IRequest<ListUsersRequest, Task<Result<ListUsersResult>>> request, CancellationToken _) => sent = (ListUsersRequest)request).ReturnsAsync(expected);
        var ordering = new OrderingMethodFromQuery<UsersOrderingProperty> { Asc = [false], OrderBy = [UsersOrderingProperty.IsActive, UsersOrderingProperty.Username] };

        // act
        var result = (await NewController().List(pagination, filter, ordering, TestContext.Current.CancellationToken)).Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Value.Should().BeSameAs(expected);
        sent.Should().NotBeNull();
        sent.Filter.Should().BeSameAs(filter);
        sent.Pagination.Should().BeSameAs(pagination);
        sent.OrderingMethod.OrderBy.Select(x => (x.Property, x.Ascending)).Should().Equal((UsersOrderingProperty.IsActive, false), (UsersOrderingProperty.Username, true));
    }

    [Fact]
    public async Task List_InvalidOrdering_Status400AndNothingSent()
    {
        // arrange
        var ordering = new OrderingMethodFromQuery<UsersOrderingProperty> { Asc = [true, true], OrderBy = [UsersOrderingProperty.Username] };

        // act
        var result = (await NewController().List(new(), new(), ordering, TestContext.Current.CancellationToken)).Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
        _mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Get_UserDoesNotExist_Status404NotFound()
    {
        // arrange
        Setup(item: null);
        var controller = NewController();

        // act
        var result = (await controller.Get(_id, DeletedItems.Exclude, cancellationToken: TestContext.Current.CancellationToken))?.Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(404);
        var problemDetails = result.Value as ProblemDetails;
        problemDetails.Should().NotBeNull();
        problemDetails.Status.Should().Be(404);
    }

    [Fact]
    public async Task Get_UserExists_Status200OK()
    {
        // arrange
        var expectedItem = NewItem();
        Setup(item: expectedItem);
        var controller = NewController();

        // act
        var result = (await controller.Get(_id, DeletedItems.Exclude, cancellationToken: TestContext.Current.CancellationToken))?.Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(200);
        result.Value.Should().BeEquivalentTo(expectedItem);
        controller.HttpContext.Response.Headers.ETag.ToString().Should().Be($"\"{_version}\"");
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(Headers.Values.PreferRepresentation, true)]
    public async Task Create_Success_Status201WithRelativeLocationAndEntityIdHeader(string? preferHeaderValue, bool expectRepresentation)
    {
        // arrange
        var expectedItem = NewItem(_id);
        var expectedLocation = $"/v1/users/{_id}";
        SetupCreate(new CreateUserResult { Id = _id, Version = _version, Model = expectRepresentation ? expectedItem : null });
        var controller = NewController(location: expectedLocation);

        // act
        var result = (await controller.Create(new CreateUser { Username = "username" }, preferHeaderValue, TestContext.Current.CancellationToken))?.Result as CreatedResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(201);
        result.Location.Should().Be(expectedLocation);
        if (expectRepresentation) result.Value.Should().BeEquivalentTo(expectedItem);
        else result.Value.Should().BeNull();
        controller.HttpContext.Response.Headers[Headers.Keys.EntityId].ToString().Should().Be(_id.ToString());
        controller.HttpContext.Response.Headers.ETag.ToString().Should().Be($"\"{_version}\"");
        _mediator.Verify(x => x.Send(It.Is<CreateUserRequest>(r => r.ReturnRepresentation == expectRepresentation), It.IsAny<CancellationToken>()), Times.Once());
    }

    [Fact]
    public async Task Create_Failure_ProblemWithoutLocationOrEntityIdHeader()
    {
        // arrange
        SetupCreate(new ConflictError(ConflictReason.UsernameExists, "conflict"));
        var controller = NewController(location: "/unexpected");

        // act
        var result = (await controller.Create(new CreateUser { Username = "username" }, null, TestContext.Current.CancellationToken))?.Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Should().NotBeOfType<CreatedResult>();
        result.StatusCode.Should().Be(409);
        controller.HttpContext.Response.Headers.ContainsKey(Headers.Keys.EntityId).Should().BeFalse();
    }

    [Fact]
    public async Task Update_Success_Status200WithUserAndNewETag()
    {
        // arrange
        var expectedItem = NewItem(_id);
        var previousVersion = Guid.CreateVersion7();
        SetupUpdate(expectedItem);
        var controller = NewController();

        // act
        var result = (await controller.Update(_id, new UpdateUser { Username = "username" }, $"\"{previousVersion}\"", TestContext.Current.CancellationToken)).Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Value.Should().Be(expectedItem);
        controller.HttpContext.Response.Headers.ETag.ToString().Should().Be($"\"{_version}\"");
        _mediator.Verify(x => x.Send(It.Is<UpdateUserRequest>(r => r.Id == _id && r.Version == previousVersion && r.CurrentUser == _currentUser), It.IsAny<CancellationToken>()), Times.Once());
    }

    [Fact]
    public async Task Update_Failure_ProblemWithoutETag()
    {
        // arrange
        SetupUpdate(new VersionMismatchError());
        var controller = NewController();

        // act
        var result = (await controller.Update(_id, new UpdateUser { Username = "username" }, $"\"{_version}\"", TestContext.Current.CancellationToken)).Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(412);
        controller.HttpContext.Response.Headers.ETag.Should().BeEmpty();
    }

    [Fact]
    public async Task Update_NoIfMatchHeader_Status428AndRequestNotSent()
    {
        // act
        var result = (await NewController().Update(_id, new UpdateUser { Username = "username" }, null, TestContext.Current.CancellationToken)).Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(428);
        _mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Delete_Success_Status204AndCurrentUserSent()
    {
        _mediator.Setup(x => x.Send(It.Is<DeleteUserRequest>(r => r.Id == _id && r.CurrentUser == _currentUser), It.IsAny<CancellationToken>())).ReturnsAsync(new Success());
        (await NewController().Delete(_id, TestContext.Current.CancellationToken)).Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task DisableAndEnable_Success_Status204AndCurrentUserSent()
    {
        // arrange
        _mediator.Setup(x => x.Send(It.Is<DisableUserRequest>(r => r.Id == _id && r.CurrentUser == _currentUser), It.IsAny<CancellationToken>())).ReturnsAsync(new Success());
        _mediator.Setup(x => x.Send(It.Is<EnableUserRequest>(r => r.Id == _id && r.CurrentUser == _currentUser), It.IsAny<CancellationToken>())).ReturnsAsync(new Success());

        // act and assert
        (await NewController().Disable(_id, TestContext.Current.CancellationToken)).Should().BeOfType<NoContentResult>();
        (await NewController().Enable(_id, TestContext.Current.CancellationToken)).Should().BeOfType<NoContentResult>();
    }

    private void SetupUpdate(Result<UserModel> result) => _mediator.Setup(x => x.Send(It.IsAny<UpdateUserRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);

    private void Setup(UserModel? item)
    {
        var result = item == null ? new Result<UserModel>(new NotFoundError(NotFoundItem.User, "not found")) : new Result<UserModel>(item);
        _mediator.Setup(x => x.Send(It.IsAny<GetUserByIdRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
    }

    private void SetupCreate(Result<CreateUserResult> result)
    {
        _mediator.Setup(x => x.Send(It.IsAny<CreateUserRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
    }

    private UsersController NewController(string? location = null)
    {
        var urlHelper = new Mock<IUrlHelper>();
        urlHelper.Setup(x => x.Action(It.Is<UrlActionContext>(c => c.Action == nameof(UsersController.Get)))).Returns(location);
        return new UsersController(logger: _logger, mediator: _mediator.Object, currentUserAccessor: new CurrentUserAccessor { User = _currentUser })
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
            Url = urlHelper.Object,
        };
    }

    private UserModel NewItem(Guid? id = null)
    {
        id ??= Guid.CreateVersion7();
        return new UserModel
        {
            Id = id.Value,
            IsActive = true,
            PersonId = Guid.CreateVersion7(),
            Username = "username",
            Version = _version,
        };
    }
}
