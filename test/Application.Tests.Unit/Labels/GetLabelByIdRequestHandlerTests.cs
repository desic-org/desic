using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Labels.Get;
using Desic.Domain.Labels;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Desic.Application.Tests.Unit.Labels;

public class GetLabelByIdRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private readonly GetLabelByIdRequestHandler _handler;

    public GetLabelByIdRequestHandlerTests() : base(o => new(o))
    {
        DbContext.Labels.AddRange(new Label { Id = 1.ToGuid(), Name = "first" }, new Label { Id = 2.ToGuid(), Name = "second" });
        DbContext.SaveChanges();
        _handler = new(NullLogger<GetLabelByIdRequestHandler>.Instance, DbContext);
    }

    [Fact]
    public async Task Handle_ExistingId_ThatLabel()
    {
        var label = (await _handler.Handle(new GetLabelByIdRequest { Id = 2.ToGuid() }, TestContext.Current.CancellationToken)).Value;
        (label.Id, label.Name).Should().Be((2.ToGuid(), "second"));
    }

    [Fact]
    public async Task Handle_UnknownId_NotFoundError()
        => (await _handler.Handle(new GetLabelByIdRequest { Id = 3.ToGuid() }, TestContext.Current.CancellationToken)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Label);
}
