using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.EntityTypes;
using Desic.Application.EntityTypes.Get;
using Desic.Domain.EntityTypes;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.EntityTypes.Get;

public class GetEntityTypeByIdRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    [Fact]
    public async Task GetEntityTypeByIdRequestSend_SeededEntityType_AllValues()
    {
        var expected = SystemEntityTypes.Label;
        (await Send(expected.Id)).Value.Should().BeEquivalentTo(new EntityTypeModel { Id = expected.Id, Key = expected.Key, Name = expected.Name });
    }

    [Fact]
    public async Task GetEntityTypeByIdRequestSend_UnknownId_NotFoundError()
        => (await Send(Guid.CreateVersion7())).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.EntityType);

    private Task<Result<EntityTypeModel>> Send(Guid id) => ServiceProvider.GetRequiredService<IMediator>().Send(new GetEntityTypeByIdRequest { Id = id }, TestContext.Current.CancellationToken);
}
