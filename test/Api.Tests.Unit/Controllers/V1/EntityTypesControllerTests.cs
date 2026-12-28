using AwesomeAssertions;
using Desic.Api.Controllers.V1;
using Desic.Api.Dtos;
using Desic.Application.Common;
using Desic.Application.Common.Interfaces;
using Desic.Application.Common.Models;
using Desic.Application.EntityTypes;
using Desic.Application.EntityTypes.Get;
using Desic.Application.EntityTypes.List;
using Desic.Domain.EntityTypes;
using Desic.Shared.Extensions;
using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Net;

namespace Desic.Api.Tests.Unit.Controllers.V1;

public class EntityTypesControllerTests
{
    private readonly ILogger<EntityTypesController> _logger = NullLogger<EntityTypesController>.Instance;
    private readonly Mock<IMediator> _mediator = new();

    [Fact]
    public async Task List_ValidRequestWithNonDefaultInputs_200OkWithExpectedResultAndSendHasExpectedValues()
    {
        // arrange
        var pagination = new Pagination
        {
            StartIndex = 1,
            Count = 10,
            IncludeTotalCount = true,
        };
        var orderingMethodFromQuery = new Dtos.OrderingMethodFromQuery<EntityTypesOrderingProperty>
        {
            Asc = [false, true],
            OrderBy = [EntityTypesOrderingProperty.Key, EntityTypesOrderingProperty.Name],
        };
        var expectedOrderingMethod = new OrderingMethod<EntityTypesOrderingProperty>
        {
            OrderBy =
            [
                new OrderBy<EntityTypesOrderingProperty> { Ascending = false, Property = EntityTypesOrderingProperty.Key},
                new OrderBy<EntityTypesOrderingProperty> { Ascending = true, Property = EntityTypesOrderingProperty.Name},
            ],
        };
        var filter = new EntityTypesFilter
        {
            Key = "aaaa",
            Name = "Name1",
        };
        var sendResult = GetSendResult(items: GetItems(count: 1), pagination: pagination);
        Setup(result: sendResult);
        var controller = NewController();

        // act
        var result = (await controller.List(pagination: pagination, filter: filter, orderingMethodFromQuery: orderingMethodFromQuery, cancellationToken: TestContext.Current.CancellationToken))?.Result as OkObjectResult;

        // assert
        _mediator.Verify(x => x.Send(It.Is<ListEntityTypesRequest>(x =>
            x.Pagination.IsEquivalentTo(pagination)
            && x.OrderingMethod.IsEquivalentTo(expectedOrderingMethod)
            && IsEquivalentTo(source: x.Filter, compare: filter)), It.IsAny<CancellationToken>()), Times.Once());
        result.Should().NotBeNull();
        result.StatusCode.Should().Be((int)HttpStatusCode.OK);
        var objectResult = result.Value as ListEntityTypesResult;
        objectResult.Should().BeEquivalentTo(sendResult.Value);
    }

    [Fact]
    public async Task List_InvalidRequestInvalidOrderingMethodFromQuery_400BadRequestWithExpectedProblemDetails()
    {
        // arrange
        var sendResult = GetSendResult(items: GetItems(count: 1), pagination: new Pagination());
        Setup(result: sendResult);
        var controller = NewController();
        var orderingMethodFromQueryInvalid = new OrderingMethodFromQuery<EntityTypesOrderingProperty>
        {
            Asc = [true, true], // has more items than OrderBy which is invalid
            OrderBy = [EntityTypesOrderingProperty.Name],
        };

        // act
        var result = (await controller.List(pagination: new(), filter: new(), orderingMethodFromQuery: orderingMethodFromQueryInvalid, cancellationToken: TestContext.Current.CancellationToken))?.Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be((int)HttpStatusCode.BadRequest);
        var objectResult = result.Value as ProblemDetails;
        objectResult.Should().NotBeNull();
        objectResult.Status.Should().Be((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task List_InvalidRequestSendReturnsError_400BadRequestWithExpectedProblemDetails()
    {
        // arrange
        Setup(result: new(new Error("Test")));
        var controller = NewController();

        // act
        var result = (await controller.List(pagination: new(), filter: new(), orderingMethodFromQuery: new(), cancellationToken: TestContext.Current.CancellationToken))?.Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be((int)HttpStatusCode.BadRequest);
        var objectResult = result.Value as ProblemDetails;
        objectResult.Should().NotBeNull();
        objectResult.Status.Should().Be((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Get_ExistingEntityType_200OkWithModelOfRequestedId()
    {
        // arrange
        var model = GetItems(count: 1).Single();
        _mediator.Setup(x => x.Send(It.Is<GetEntityTypeByIdRequest>(x => x.Id == 7.ToGuid()), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<EntityTypeModel>(model));

        // act
        var result = (await NewController().Get(7.ToGuid(), TestContext.Current.CancellationToken)).Result as OkObjectResult;

        // assert
        result.Should().NotBeNull();
        result.Value.Should().BeSameAs(model);
    }

    [Fact]
    public async Task Get_EntityTypeDoesNotExist_404NotFound()
    {
        // arrange
        _mediator.Setup(x => x.Send(It.IsAny<GetEntityTypeByIdRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Result<EntityTypeModel>(new NotFoundError(NotFoundItem.EntityType, "not found")));

        // act
        var result = (await NewController().Get(7.ToGuid(), TestContext.Current.CancellationToken)).Result as ObjectResult;

        // assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be((int)HttpStatusCode.NotFound);
        result.Value.Should().BeOfType<ProblemDetails>();
    }

    private void Setup(Result<ListEntityTypesResult>? result = null)
    {
        result ??= new((ListEntityTypesResult)null!);
        _mediator.Setup(x => x.Send(It.IsAny<ListEntityTypesRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(result.Value);
    }

    private static Result<ListEntityTypesResult> GetSendResult(IEnumerable<EntityTypeModel>? items = null, IPagination? pagination = null)
    {
        return new Result<ListEntityTypesResult>(new ListEntityTypesResult
        {
            Items = items?.ToList() ?? [],
            StartIndex = pagination?.StartIndex ?? 0,
            TotalCount = (pagination?.IncludeTotalCount ?? false) ? 100 : null,
        });
    }

    private EntityTypesController NewController()
    {
        return new EntityTypesController(logger: _logger, mediator: _mediator.Object);
    }

    private static IEnumerable<EntityTypeModel> GetItems(int count)
    {
        for (var i = 0; i < count; ++i) // count must be <= 26 for key values to be unique using generation method below
        {
            yield return new EntityTypeModel
            {
                Key = new string((char)('a' + i),
                EntityType.LengthKey),
                Name = $"Name{i}",
            };
        }
    }

    private static bool IsEquivalentTo(EntityTypesFilter source, EntityTypesFilter compare)
    {
        return source.Key == compare.Key && source.Name == compare.Name;
    }
}
