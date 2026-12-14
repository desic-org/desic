using AwesomeAssertions;
using Desic.Api.Controllers.V1;
using Desic.Application.CldrLocales.List;
using Desic.Application.Common;
using Desic.Application.Common.Models;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace Desic.Api.Tests.Unit.Controllers.V1;

public class CldrLocalesControllerTests
{
    [Fact]
    public async Task List_ValidRequest_SentWithPaginationAndResultReturned()
    {
        // arrange
        var pagination = new Pagination { Count = 10, StartIndex = 1 };
        var expected = new ListCldrLocalesResult { StartIndex = 1 };
        var mediator = new Mock<IMediator>();
        mediator.Setup(x => x.Send(It.Is<ListCldrLocalesRequest>(r => r.Pagination == pagination), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<ListCldrLocalesResult>(expected));

        // act
        var result = await new CldrLocalesController(mediator.Object).List(pagination, TestContext.Current.CancellationToken);

        // assert
        result.Result.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeSameAs(expected);
    }
}
