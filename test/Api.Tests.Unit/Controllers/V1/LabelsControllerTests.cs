using AwesomeAssertions;
using Desic.Api.Controllers.V1;
using Desic.Api.Dtos;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Labels;
using Desic.Application.Labels.Get;
using Desic.Application.Labels.List;
using Desic.Shared.Extensions;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Desic.Api.Tests.Unit.Controllers.V1;

public class LabelsControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly LabelsController _controller;

    public LabelsControllerTests() => _controller = new(NullLogger<LabelsController>.Instance, _mediator.Object);

    [Fact]
    public async Task List_NonDefaultInputs_200OkWithResultOfRequestWithThem()
    {
        // arrange
        var (pagination, filter, expected) = (new Pagination { Count = 10, StartIndex = 1 }, new LabelsFilter { Name = "a" }, new ListLabelsResult());
        _mediator.Setup(x => x.Send(It.IsAny<ListLabelsRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<ListLabelsResult>(expected));

        // act
        var result = (await _controller.List(pagination, filter, new OrderingMethodFromQuery<LabelsOrderingProperty> { Asc = [false], OrderBy = [LabelsOrderingProperty.ModifiedOn] }, TestContext.Current.CancellationToken)).Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Value.Should().BeSameAs(expected);
        _mediator.Verify(x => x.Send(It.Is<ListLabelsRequest>(x => ReferenceEquals(x.Pagination, pagination) && ReferenceEquals(x.Filter, filter)
            && x.OrderingMethod.OrderBy.Single() == new OrderBy<LabelsOrderingProperty> { Ascending = false, Property = LabelsOrderingProperty.ModifiedOn }), It.IsAny<CancellationToken>()), Times.Once());
    }

    [Fact]
    public async Task List_MoreAscThanOrderBy_400BadRequestWithoutRequest()
    {
        var result = (await _controller.List(new(), new(), new OrderingMethodFromQuery<LabelsOrderingProperty> { Asc = [true, true], OrderBy = [LabelsOrderingProperty.Name] }, TestContext.Current.CancellationToken)).Result as ObjectResult;
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
        _mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Get_ExistingLabel_200OkWithModelOfRequestedId()
    {
        var model = new LabelModel { Name = "a" };
        _mediator.Setup(x => x.Send(It.Is<GetLabelByIdRequest>(x => x.Id == 7.ToGuid()), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<LabelModel>(model));
        ((await _controller.Get(7.ToGuid(), TestContext.Current.CancellationToken)).Result as OkObjectResult)!.Value.Should().BeSameAs(model);
    }

    [Fact]
    public async Task Get_LabelDoesNotExist_404NotFound()
    {
        _mediator.Setup(x => x.Send(It.IsAny<GetLabelByIdRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<LabelModel>(new NotFoundError(NotFoundItem.Label, "not found")));
        ((await _controller.Get(7.ToGuid(), TestContext.Current.CancellationToken)).Result as ObjectResult)!.StatusCode.Should().Be(404);
    }
}
