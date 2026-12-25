using AwesomeAssertions;
using Desic.Application.Common.Models;
using Desic.Application.EntityTypes;
using Desic.Application.Users;
using Desic.Domain.Common.Entities;
using Desic.Domain.Iso3166Countries;
using Desic.Shared.Extensions;

namespace Desic.Application.Tests.Unit.Common.Models;

public class CommonFilterTests
{
    // a list that has filters gets the ones that fit the base class of its entity (the folders of both have the same name)
    [Fact]
    public void Filters_OfAllLists_DeriveFromTheFilterThatFitsTheEntity()
    {
        var entities = typeof(BaseEntity).Assembly.GetTypes().Where(x => x.IsSubclassOf(typeof(BaseEntity)) && !x.IsAbstract).ToList();
        var filters = typeof(Filter).Assembly.GetTypes().Where(x => x.IsSubclassOf(typeof(Filter)) && !x.IsAbstract).Except([typeof(EntityTypesFilter)]).ToList(); // the api doesn't return the id of an entity type

        filters.Should().NotBeEmpty().And.AllSatisfy(filter =>
        {
            var entity = entities.Single(x => x.Namespace!.Split('.')[^1] == filter.Namespace!.Split('.')[^1]);
            filter.BaseType.Should().Be(GetFilter(entity), because: $"{entity.Name} derives from {entity.BaseType!.Name}");
        });
    }

    [Fact]
    public void ToString_AllCommonFiltersSet_ContainsTheirValues() // for the log, where the generated ToString only has the type of a list
    {
        var on = new DateTime(2026, 12, 9, 15, 5, 0, DateTimeKind.Utc).AddTicks(1);
        var filter = new UsersFilter
        {
            Id = [1.ToGuid(), 2.ToGuid()],
            CreatedById = [3.ToGuid()],
            CreatedByTypeKey = ["user", "proc"],
            CreatedOnMin = on,
            CreatedOnMax = on.AddDays(1),
            ModifiedById = [4.ToGuid()],
            ModifiedByTypeKey = ["labl"],
            ModifiedOnMin = on.AddDays(2),
            ModifiedOnMax = on.AddDays(3),
            Deleted = DeletedItems.Only,
            DeletedById = [5.ToGuid()],
            DeletedByTypeKey = ["user"],
            DeletedOnMin = on.AddDays(4),
            DeletedOnMax = on.AddDays(5),
            IsActive = true,
            RoleId = [6.ToGuid(), 7.ToGuid()],
        };

        filter.ToString().Should().Be($"UsersFilter {{ Id = [{1.ToGuid()}, {2.ToGuid()}], CreatedById = [{3.ToGuid()}], CreatedByTypeKey = [user, proc], CreatedOnMax = 2026-12-10T15:05:00.0000001Z, CreatedOnMin = 2026-12-09T15:05:00.0000001Z, "
            + $"ModifiedById = [{4.ToGuid()}], ModifiedByTypeKey = [labl], ModifiedOnMax = 2026-12-12T15:05:00.0000001Z, ModifiedOnMin = 2026-12-11T15:05:00.0000001Z, "
            + $"Deleted = Only, DeletedById = [{5.ToGuid()}], DeletedByTypeKey = [user], DeletedOnMax = 2026-12-14T15:05:00.0000001Z, DeletedOnMin = 2026-12-13T15:05:00.0000001Z, IsActive = True, Role = , RoleId = [{6.ToGuid()}, {7.ToGuid()}], Username = , UsernameContains =  }}");
    }

    [Fact]
    public void ToString_NothingSet_NoValues()
        => new UsersFilter().ToString().Should().Be("UsersFilter { Id = , CreatedById = , CreatedByTypeKey = , CreatedOnMax = , CreatedOnMin = , ModifiedById = , ModifiedByTypeKey = , ModifiedOnMax = , ModifiedOnMin = , Deleted = Exclude, DeletedById = , DeletedByTypeKey = , DeletedOnMax = , DeletedOnMin = , IsActive = , Role = , RoleId = , Username = , UsernameContains =  }");

    private static Type GetFilter(Type entity)
    {
        if (entity.IsSubclassOf(typeof(SoftDeletableEntity)) && entity != typeof(Iso3166Country)) return typeof(SoftDeletableFilter); // countries are only deleted by the seeding, so their deleted records can't be requested
        if (entity.IsSubclassOf(typeof(ModifiableEntity))) return typeof(ModifiableFilter);
        return entity.IsSubclassOf(typeof(CreatableEntity)) ? typeof(CreatableFilter) : typeof(BaseFilter);
    }
}
