using AwesomeAssertions;
using Desic.Api.Controllers.V1;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using Desic.Application.IanaTimeZones.List;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace Desic.Api.Tests.Unit.Controllers.V1;

public class IanaTimeZonesControllerTests
{
    [Fact]
    public async Task List_ValidRequest_SentWithPaginationAndResultReturned()
    {
        // arrange
        var pagination = new Pagination { Count = 10, StartIndex = 1 };
        var expected = new ListIanaTimeZonesResult { StartIndex = 1 };
        var mediator = new Mock<IMediator>();
        mediator.Setup(x => x.Send(It.Is<ListIanaTimeZonesRequest>(r => r.Pagination == pagination), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<ListIanaTimeZonesResult>(expected));

        // act
        var result = await new IanaTimeZonesController(mediator.Object).List(pagination, TestContext.Current.CancellationToken);

        // assert
        result.Result.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeSameAs(expected);
    }
}
