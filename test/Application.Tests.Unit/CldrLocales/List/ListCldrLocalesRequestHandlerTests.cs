using AwesomeAssertions;
using Desic.Application.CldrLocales;
using Desic.Application.CldrLocales.List;
using Desic.Application.Common.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Desic.Application.Tests.Unit.CldrLocales.List;

public class ListCldrLocalesRequestHandlerTests
{
    private const int MaximumAllowedCount = ListCldrLocalesRequestHandler.MaximumAllowedCount;
    private const int TotalCount = MaximumAllowedCount + 10;

    [Theory]
    [InlineData(0, 0, -1, 0)]                                         // negative count treated as 0
    [InlineData(0, 0, 0, 0)]
    [InlineData(0, 1, 1, 0)]
    [InlineData(0, MaximumAllowedCount, MaximumAllowedCount, 0)]
    [InlineData(0, MaximumAllowedCount, MaximumAllowedCount + 1, 0)]  // count capped at the maximum
    [InlineData(0, 1, 1, -1)]                                         // negative start index treated as 0
    [InlineData(1, 1, 1, 1)]
    [InlineData(TotalCount - 1, 1, 10, TotalCount - 1)]               // only the last one is left
    [InlineData(0, 0, 1, TotalCount)]                                 // after the last one
    [InlineData(0, 0, 1, int.MaxValue)]
    public async Task Handle_SpecifiedPagination_ExpectedPageInTheSameOrder(int expectedMinIndex, int expectedCount, int count, int startIndex)
    {
        // act
        var result = await Handle(new Pagination { Count = count, IncludeTotalCount = true, StartIndex = startIndex });

        // assert
        result.Items.Select(x => x.Tag).Should().Equal(Enumerable.Range(expectedMinIndex, expectedCount).Select(GetTag));
        result.StartIndex.Should().Be(Math.Max(startIndex, 0));
        result.TotalCount.Should().Be(TotalCount);
    }

    [Fact]
    public async Task Handle_DefaultPagination_FirstPageWithoutTotalCount()
    {
        // act
        var result = await Handle(new Pagination());

        // assert
        result.Items.Should().HaveCount(50);
        result.TotalCount.Should().BeNull();
    }

    private static string GetTag(int index) => $"tag-{index:0000}";

    private static async Task<ListCldrLocalesResult> Handle(Pagination pagination)
    {
        var locales = new Mock<ICldrLocales>();
        locales.Setup(x => x.Tags).Returns([.. Enumerable.Range(0, TotalCount).Select(GetTag)]);
        var handler = new ListCldrLocalesRequestHandler(logger: NullLogger<ListCldrLocalesRequestHandler>.Instance, locales: locales.Object);
        return (await handler.Handle(new ListCldrLocalesRequest { Pagination = pagination }, TestContext.Current.CancellationToken)).Value;
    }
}
