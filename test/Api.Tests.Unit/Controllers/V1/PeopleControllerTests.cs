using AwesomeAssertions;
using Desic.Api.Common;
using Desic.Api.Controllers.V1;
using Desic.Api.Dtos;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.People;
using Desic.Application.People.Get;
using Desic.Application.People.List;
using Desic.Application.Users.Current;
using DispatchR;
using DispatchR.Abstractions.Send;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Desic.Api.Tests.Unit.Controllers.V1;

public class PeopleControllerTests
{
    private readonly Guid _id = new("00000000-0000-0000-0000-000000000001");
    private readonly Guid _version = new("00000000-0000-0000-0000-00000000000a");
    private readonly CurrentUser _currentUser = new(Id: Guid.CreateVersion7(), Username: "current", Permissions: new HashSet<string>());
    private readonly Mock<IMediator> _mediator = new();

    [Fact]
    public async Task List_ValidRequest_Status200AndExpectedRequestSent()
    {
        // arrange
        var filter = new PeopleFilter { HasUser = true };
        var pagination = new Pagination { Count = 5, StartIndex = 10 };
        var expected = new ListPeopleResult { Items = [], StartIndex = 10 };
        ListPeopleRequest? sent = null;
        _mediator.Setup(x => x.Send(It.IsAny<ListPeopleRequest>(), It.IsAny<CancellationToken>())).Callback((IRequest<ListPeopleRequest, Task<Result<ListPeopleResult>>> request, CancellationToken _) => sent = (ListPeopleRequest)request).ReturnsAsync(expected);
        var ordering = new OrderingMethodFromQuery<PeopleOrderingProperty> { Asc = [false], OrderBy = [PeopleOrderingProperty.FamilyName, PeopleOrderingProperty.GivenName] };

        // act
        var result = (await NewController().List(pagination, filter, ordering, TestContext.Current.CancellationToken)).Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Value.Should().BeSameAs(expected);
        sent.Should().NotBeNull();
        sent.Filter.Should().BeSameAs(filter);
        sent.Pagination.Should().BeSameAs(pagination);
        sent.OrderingMethod.OrderBy.Select(x => (x.Property, x.Ascending)).Should().Equal((PeopleOrderingProperty.FamilyName, false), (PeopleOrderingProperty.GivenName, true));
    }

    [Fact]
    public async Task List_InvalidOrdering_Status400AndNothingSent()
    {
        // arrange
        var ordering = new OrderingMethodFromQuery<PeopleOrderingProperty> { Asc = [true, true], OrderBy = [PeopleOrderingProperty.DisplayName] };

        // act
        var result = (await NewController().List(new(), new(), ordering, TestContext.Current.CancellationToken)).Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
        _mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Get_PersonDoesNotExist_Status404NotFound()
    {
        // arrange
        _mediator.Setup(x => x.Send(It.IsAny<GetPersonByIdRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new NotFoundError(NotFoundItem.Person, "not found"));

        // act
        var result = (await NewController().Get(_id, DeletedItems.Exclude, cancellationToken: TestContext.Current.CancellationToken)).Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task Get_PersonExists_Status200OKWithETagAndCallerSent()
    {
        // arrange
        var expected = new PersonModel { Id = _id, DisplayNameSource = default, GivenNameSource = default, FamilyNameSource = default, LocaleSource = default, TimeZoneSource = default, Version = _version };
        _mediator.Setup(x => x.Send(It.Is<GetPersonByIdRequest>(r => r.Id == _id && r.CurrentUser == _currentUser), It.IsAny<CancellationToken>())).ReturnsAsync(expected);
        var controller = NewController();

        // act
        var result = (await controller.Get(_id, DeletedItems.Exclude, cancellationToken: TestContext.Current.CancellationToken)).Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Value.Should().BeSameAs(expected);
        controller.HttpContext.Response.Headers.ETag.ToString().Should().Be($"\"{_version}\"");
    }

    private PeopleController NewController() => new(logger: NullLogger<PeopleController>.Instance, mediator: _mediator.Object, currentUserAccessor: new CurrentUserAccessor { User = _currentUser })
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
    };
}
