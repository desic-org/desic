using AwesomeAssertions;
using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Models;
using Desic.Domain.Common.Entities;
using System.Linq.Expressions;
using System.Reflection;

namespace Desic.Application.Tests.Unit.Common.Infrastructure;

// finds the orderers of all lists itself, so a new one is checked without changing these tests
public class CommonOrdererTests
{
    // a list that has the common filters also has the orders that go with them, e.g. SoftDeletableOrderer with SoftDeletableFilter (CommonFilterTests verifies that the filter fits the entity)
    [Fact]
    public void Orderers_OfAllLists_DeriveFromTheOrdererThatFitsTheFilter()
    {
        GetTypes(typeof(BaseOrderer<,>)).Select(x => (x.Namespace, x.BaseType!.Name.Split('`')[0]))
            .Should().NotBeEmpty().And.BeEquivalentTo(GetTypes(typeof(BaseFilter)).Select(x => (x.Namespace, x.BaseType!.Name.Replace("Filter", "Orderer", StringComparison.Ordinal))));
    }

    [Fact]
    public void Orderers_OfAllLists_EveryValueIsConnectedToThePropertyWithItsName()
    {
        var entities = typeof(BaseEntity).Assembly.GetTypes().Where(x => x.IsSubclassOf(typeof(BaseEntity)) && !x.IsAbstract).ToList();

        GetTypes(typeof(EnumQueryableOrderer<,>)).Should().NotBeEmpty().And.AllSatisfy(type =>
        {
            var entity = entities.Single(x => x.Namespace!.Split('.')[^1] == type.Namespace!.Split('.')[^1]); // the folders of both have the same name
            var orderer = Activator.CreateInstance(type.IsGenericTypeDefinition ? type.MakeGenericType(entity) : type);
            var property = BaseTypes(orderer!.GetType()).Single(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(EnumQueryableOrderer<,>)).GetGenericArguments()[0];
            typeof(CommonOrdererTests).GetMethod(nameof(AssertConnected), BindingFlags.NonPublic | BindingFlags.Static)!.MakeGenericMethod(property, entity).Invoke(null, [orderer]);
        });
    }

    private static void AssertConnected<TEnum, TSource>(EnumQueryableOrderer<TEnum, TSource> orderer) where TEnum : struct, Enum
    {
        foreach (var value in Enum.GetValues<TEnum>())
        {
            var query = orderer.ApplyOrderingMethod(Array.Empty<TSource>().AsQueryable(), new OrderingMethod<TEnum> { OrderBy = [new() { Property = value }] }); // throws when it isn't connected

            if (typeof(TSource).GetProperty(value.ToString()) == null) continue; // from somewhere else, e.g. another table
            var orderBy = (MethodCallExpression)((MethodCallExpression)query.Expression).Arguments[0]; // the last one is what is unique, e.g. the id
            var keySelector = (LambdaExpression)((UnaryExpression)orderBy.Arguments[1]).Operand;
            keySelector.Body.Should().BeAssignableTo<MemberExpression>(because: $"{typeof(TEnum).Name}.{value}").Which.Member.Name.Should().Be(value.ToString(), because: typeof(TEnum).Name);
        }
    }

    private static IEnumerable<Type> GetTypes(Type baseType) => typeof(Filter).Assembly.GetTypes().Where(x => !x.IsAbstract && BaseTypes(x).Select(x => x.IsGenericType ? x.GetGenericTypeDefinition() : x).Contains(baseType));

    private static IEnumerable<Type> BaseTypes(Type type)
    {
        for (var x = type.BaseType; x != null; x = x.BaseType) yield return x;
    }
}
