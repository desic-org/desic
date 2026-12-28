using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Processes.Get;
using Desic.Domain.Processes;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Desic.Application.Tests.Unit.Processes;

public class GetProcessByIdRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private readonly GetProcessByIdRequestHandler _handler;

    public GetProcessByIdRequestHandlerTests() : base(o => new(o))
    {
        DbContext.Processes.AddRange(new Process { Id = 1.ToGuid(), Name = "first" }, new Process { Id = 2.ToGuid(), Name = "second" });
        DbContext.SaveChanges();
        _handler = new(NullLogger<GetProcessByIdRequestHandler>.Instance, DbContext);
    }

    [Fact]
    public async Task Handle_ExistingId_ThatProcess()
    {
        var process = (await _handler.Handle(new GetProcessByIdRequest { Id = 2.ToGuid() }, TestContext.Current.CancellationToken)).Value;
        (process.Id, process.Name).Should().Be((2.ToGuid(), "second"));
    }

    [Fact]
    public async Task Handle_UnknownId_NotFoundError()
        => (await _handler.Handle(new GetProcessByIdRequest { Id = 3.ToGuid() }, TestContext.Current.CancellationToken)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Process);
}
