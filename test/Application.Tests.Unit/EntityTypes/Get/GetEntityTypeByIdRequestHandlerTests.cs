using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.EntityTypes;
using Desic.Application.EntityTypes.Get;
using Desic.Domain.EntityTypes;
using Desic.Shared.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Desic.Application.Tests.Unit.EntityTypes.Get;

public class GetEntityTypeByIdRequestHandlerTests : InMemoryEfCoreDependencyTests<TestApplicationDbContext>
{
    private readonly GetEntityTypeByIdRequestHandler _handler;

    public GetEntityTypeByIdRequestHandlerTests() : base(o => new(o))
    {
        DbContext.EntityTypes.AddRange(new EntityType { Id = 1.ToGuid(), Key = "aaaa", Name = "First" }, new EntityType { Id = 2.ToGuid(), Key = "bbbb", Name = "Second" });
        DbContext.SaveChanges();
        _handler = new(NullLogger<GetEntityTypeByIdRequestHandler>.Instance, DbContext);
    }

    [Fact]
    public async Task Handle_ExistingId_ThatEntityType()
        => (await _handler.Handle(new GetEntityTypeByIdRequest { Id = 2.ToGuid() }, TestContext.Current.CancellationToken)).Value.Should().BeEquivalentTo(new EntityTypeModel { Id = 2.ToGuid(), Key = "bbbb", Name = "Second" });

    [Fact]
    public async Task Handle_UnknownId_NotFoundError()
        => (await _handler.Handle(new GetEntityTypeByIdRequest { Id = 3.ToGuid() }, TestContext.Current.CancellationToken)).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.EntityType);
}
