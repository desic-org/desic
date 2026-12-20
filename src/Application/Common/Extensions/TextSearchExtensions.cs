using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Text;

namespace Desic.Application.Common.Extensions;

internal static class TextSearchExtensions
{
    // the items of which at least one of the properties contains the text, ignoring capitals on every database
    // only for searching: this reads every row, so compare an exact value with ==, which can use an index (a name that ignores capitals has a collation for that, see new-entity.md)
    public static IQueryable<T> WhereContains<T>(this IQueryable<T> source, string text, params Expression<Func<T, string?>>[] properties)
    {
        var lower = text.ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // translated to LOWER in SQL, which has no culture
        // for a few letters (e.g. the Turkish İ) SQL Server has another lowercase than .NET, so a text with other characters than plain ASCII is also searched as typed
        Expression<Func<string?, bool>> contains = Ascii.IsValid(text)
            ? x => x != null && x.ToLower().Contains(lower)
            : x => x != null && (x.Contains(text) || x.ToLower().Contains(lower));
#pragma warning restore CA1304, CA1311, CA1862
        var item = Expression.Parameter(typeof(T), "x");
        var condition = properties
            .Select(x => Replace(contains.Body, contains.Parameters[0], Replace(x.Body, x.Parameters[0], item)))
            .Aggregate(Expression.OrElse);
        return source.Where(Expression.Lambda<Func<T, bool>>(condition, item));
    }

    private static Expression Replace(Expression body, ParameterExpression parameter, Expression replacement)
        => new ParameterReplacer(parameter, replacement).Visit(body);

    private sealed class ParameterReplacer(ParameterExpression parameter, Expression replacement) : ExpressionVisitor
    {
        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node) => node == parameter ? replacement : base.Visit(node);
    }
}
