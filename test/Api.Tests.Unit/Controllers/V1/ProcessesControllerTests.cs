using AwesomeAssertions;
using Desic.Api.Controllers.V1;
using Desic.Api.Dtos;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.Processes;
using Desic.Application.Processes.Get;
using Desic.Application.Processes.List;
using Desic.Shared.Extensions;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Desic.Api.Tests.Unit.Controllers.V1;

public class ProcessesControllerTests
{
    private readonly Mock<IMediator> _mediator = new();
    private readonly ProcessesController _controller;

    public ProcessesControllerTests() => _controller = new(NullLogger<ProcessesController>.Instance, _mediator.Object);

    [Fact]
    public async Task List_NonDefaultInputs_200OkWithResultOfRequestWithThem()
    {
        // arrange
        var (pagination, filter, expected) = (new Pagination { Count = 10, StartIndex = 1 }, new ProcessesFilter { Name = "a" }, new ListProcessesResult());
        _mediator.Setup(x => x.Send(It.IsAny<ListProcessesRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<ListProcessesResult>(expected));

        // act
        var result = (await _controller.List(pagination, filter, new OrderingMethodFromQuery<ProcessesOrderingProperty> { Asc = [false], OrderBy = [ProcessesOrderingProperty.ModifiedOn] }, TestContext.Current.CancellationToken)).Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Value.Should().BeSameAs(expected);
        _mediator.Verify(x => x.Send(It.Is<ListProcessesRequest>(x => ReferenceEquals(x.Pagination, pagination) && ReferenceEquals(x.Filter, filter)
            && x.OrderingMethod.OrderBy.Single() == new OrderBy<ProcessesOrderingProperty> { Ascending = false, Property = ProcessesOrderingProperty.ModifiedOn }), It.IsAny<CancellationToken>()), Times.Once());
    }

    [Fact]
    public async Task List_MoreAscThanOrderBy_400BadRequestWithoutRequest()
    {
        var result = (await _controller.List(new(), new(), new OrderingMethodFromQuery<ProcessesOrderingProperty> { Asc = [true, true], OrderBy = [ProcessesOrderingProperty.Name] }, TestContext.Current.CancellationToken)).Result as ObjectResult;
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(400);
        _mediator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Get_ExistingProcess_200OkWithModelOfRequestedId()
    {
        var model = new ProcessModel { Name = "a" };
        _mediator.Setup(x => x.Send(It.Is<GetProcessByIdRequest>(x => x.Id == 7.ToGuid()), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<ProcessModel>(model));
        ((await _controller.Get(7.ToGuid(), TestContext.Current.CancellationToken)).Result as OkObjectResult)!.Value.Should().BeSameAs(model);
    }

    [Fact]
    public async Task Get_ProcessDoesNotExist_404NotFound()
    {
        _mediator.Setup(x => x.Send(It.IsAny<GetProcessByIdRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<ProcessModel>(new NotFoundError(NotFoundItem.Process, "not found")));
        ((await _controller.Get(7.ToGuid(), TestContext.Current.CancellationToken)).Result as ObjectResult)!.StatusCode.Should().Be(404);
    }
}
