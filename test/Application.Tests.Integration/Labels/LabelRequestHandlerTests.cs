using AwesomeAssertions;
using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Interfaces;
using Desic.Application.Labels;
using Desic.Application.Labels.Get;
using Desic.Application.Labels.List;
using Desic.Domain.Labels;
using Desic.Testing.Integration.Db;
using DispatchR;
using Microsoft.Extensions.DependencyInjection;

namespace Desic.Application.Tests.Integration.Labels;

public class LabelRequestHandlerTests(SeededAppDatabase testDatabase) : TestHostDependencyTests(testDatabase), IClassFixture<SeededAppDatabase>
{
    [Fact]
    public async Task GetLabelByIdRequestSend_SeededLabel_AllValues()
    {
        var label = (await Get(SystemLabels.System.Id)).Value;
        (label.Id, label.Name).Should().Be((SystemLabels.System.Id, SystemLabels.System.Name));
        label.Created.On.Should().BeAfter(default).And.BeIn(DateTimeKind.Utc);
        label.Modified.By.Type.Key.Should().NotBeEmpty();
    }

    [Fact]
    public async Task GetLabelByIdRequestSend_UnknownId_NotFoundError()
        => (await Get(Guid.CreateVersion7())).Error.Should().BeOfType<NotFoundError>().Which.Item.Should().Be(NotFoundItem.Label);

    [Fact]
    public async Task ListLabelsRequestSend_Name_CapitalsOnlyIgnoredBySearch()
    {
        (await ListNames(new LabelsFilter { Name = "System" })).Should().Equal("System");
        (await ListNames(new LabelsFilter { Name = "system" })).Should().BeEmpty();
        (await ListNames(new LabelsFilter { NameContains = "sYST" })).Should().Equal("System");
    }

    // also verifies that the database accepts each property together with the id that is added at the end, including the id itself
    [Theory]
    [InlineData(LabelsOrderingProperty.CreatedOn)]
    [InlineData(LabelsOrderingProperty.Id)]
    [InlineData(LabelsOrderingProperty.ModifiedOn)]
    [InlineData(LabelsOrderingProperty.Name)]
    public async Task ListLabelsRequestSend_OrderedByProperty_OtherDirectionIsTheReverse(LabelsOrderingProperty property)
    {
        var prefix = $"ordered-{property}-";
        for (var i = 1; i <= 3; ++i) await Change(x => x.Labels.Add(NewLabel(x, $"{prefix}{i}")));

        var ascending = await ListNames(new LabelsFilter { NameContains = prefix }, property, ascending: true);
        ascending.Should().HaveCount(3);
        if (property != LabelsOrderingProperty.Id) ascending.Should().Equal($"{prefix}1", $"{prefix}2", $"{prefix}3"); // each database has its own order of ids
        (await ListNames(new LabelsFilter { NameContains = prefix }, property, ascending: false)).Should().Equal(ascending.AsEnumerable().Reverse());
    }

    // nothing deletes labels now, but one that is deleted in the database has to disappear
    [Fact]
    public async Task LabelRequestsSend_DeletedLabel_NotReturned()
    {
        var id = Guid.Empty;
        await Change(x => id = x.Labels.Add(NewLabel(x, "deleted-label")).Entity.Id);
        (await Get(id)).IsSuccess.Should().BeTrue();

        await Change(x => x.Labels.Remove(x.Labels.WhereNotDeleted().Single(x => x.Id == id))); // becomes a soft delete

        (await Get(id)).Error.Should().BeOfType<NotFoundError>();
        (await ListNames(new LabelsFilter { Id = [id] })).Should().BeEmpty();
    }

    private static Label NewLabel(IApplicationDbContext dbContext, string name) => new() { Id = dbContext.CreateSequentialGuid(), Name = name };

    private async Task Change(Action<IApplicationDbContext> change)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        change(dbContext);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private Task<Result<LabelModel>> Get(Guid id) => Run(x => x.Send(new GetLabelByIdRequest { Id = id }, TestContext.Current.CancellationToken));

    private async Task<List<string>> ListNames(LabelsFilter filter, LabelsOrderingProperty property = default, bool ascending = true)
    {
        var request = new ListLabelsRequest { Filter = filter, OrderingMethod = new() { OrderBy = [new() { Ascending = ascending, Property = property }] } };
        return [.. (await Run(x => x.Send(request, TestContext.Current.CancellationToken))).Value.Items.Select(x => x.Name)];
    }

    private async Task<T> Run<T>(Func<IMediator, Task<T>> action)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<IMediator>());
    }
}
