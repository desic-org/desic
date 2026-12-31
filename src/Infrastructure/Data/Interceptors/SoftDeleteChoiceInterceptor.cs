using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using System.Linq.Expressions;

namespace Desic.Infrastructure.Data.Interceptors;

// refuses a query that reads a table with soft delete without saying what to do with deleted records, see SoftDeleteQueries
// runs once for every different query, when EF Core compiles it; a query that is refused isn't kept, so it is refused every time
// it only sees the tables that a query names itself, not the ones that it reaches through a navigation property
internal sealed class SoftDeleteChoiceInterceptor : IQueryExpressionInterceptor
{
    internal static readonly SoftDeleteChoiceInterceptor Instance = new();

    private SoftDeleteChoiceInterceptor() { }

    public Expression QueryCompilationStarting(Expression queryExpression, QueryExpressionEventData eventData)
    {
        var visitor = new ChoiceVisitor();
        visitor.Visit(queryExpression);
        if (visitor.WithoutChoice.Count == 0) return queryExpression;
        throw new InvalidOperationException($"A query reads {string.Join(" and ", visitor.WithoutChoice)} without a choice about deleted records. Add WhereNotDeleted() after the table, or IncludingDeletedUnchecked() if it has to find deleted ones too.");
    }

    private sealed class ChoiceVisitor : ExpressionVisitor
    {
        // methods that a choice can come after, because they return the same records or fewer of them, whatever the choice is
        private static readonly HashSet<string> _keepsMeaning =
        [
            nameof(Queryable.Where), nameof(Queryable.OrderBy), nameof(Queryable.OrderByDescending), nameof(Queryable.ThenBy), nameof(Queryable.ThenByDescending),
            nameof(EntityFrameworkQueryableExtensions.AsTracking), nameof(EntityFrameworkQueryableExtensions.AsNoTracking), nameof(EntityFrameworkQueryableExtensions.Include), nameof(EntityFrameworkQueryableExtensions.ThenInclude),
            nameof(EntityFrameworkQueryableExtensions.AsNoTrackingWithIdentityResolution), nameof(EntityFrameworkQueryableExtensions.TagWith), nameof(RelationalQueryableExtensions.AsSplitQuery), nameof(RelationalQueryableExtensions.AsSingleQuery),
        ];
        private bool _chosen; // whether a choice was already found after the expression that is visited

        internal SortedSet<string> WithoutChoice { get; } = [];

        // a query is nested the other way around: the method that is called last is visited first, and the table last
        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            var chosen = IsChoice(node) || (_chosen && _keepsMeaning.Contains(node.Method.Name));
            _chosen = false;
            Visit(node.Object);
            for (var i = 0; i < node.Arguments.Count; i++)
            {
                _chosen = chosen && i == 0; // only for the source, not for the tables in e.g. a condition
                Visit(node.Arguments[i]);
            }
            _chosen = false;
            return node;
        }

        protected override Expression VisitExtension(Expression node)
        {
            if (node is not EntityQueryRootExpression table) return base.VisitExtension(node);
            if (!_chosen && table.EntityType.ClrType.IsAssignableTo(typeof(SoftDeletableEntity))) WithoutChoice.Add(table.EntityType.ClrType.Name);
            return node;
        }

        private static bool IsChoice(MethodCallExpression node) =>
            (node.Method.Name == nameof(EntityFrameworkQueryableExtensions.IgnoreQueryFilters) && node.Arguments is [_, ConstantExpression { Value: IEnumerable<string> names }] && names.Contains(SoftDeleteQueries.IncludingDeletedMark))
            || (node.Method.Name == nameof(Queryable.Where) && node.Method.DeclaringType == typeof(Queryable) && IsNotDeleted(node.Arguments[1]));

        // exactly x => x.DeletedOn == null
        private static bool IsNotDeleted(Expression predicate) =>
            predicate is UnaryExpression { Operand: LambdaExpression { Body: BinaryExpression { NodeType: ExpressionType.Equal } comparison } lambda }
            && comparison.Left is MemberExpression { Member.Name: nameof(SoftDeletableEntity.DeletedOn) } member && member.Expression == lambda.Parameters[0]
            && comparison.Right is ConstantExpression { Value: null } or UnaryExpression { Operand: ConstantExpression { Value: null } };
    }
}
