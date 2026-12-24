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

    // how well an item matches the text, to put the best matches first in the order of a list that is searched with WhereContains, ignoring capitals in the same way:
    // 1 when the property is exactly the text, 2 when it starts with it, 3 when a later word does (so with a space before it), and 4 for all others
    public static Expression<Func<T, int>> GetMatchGroup<T>(string text, Expression<Func<T, string>> property)
    {
        var lower = text.ToLowerInvariant();
        var word = $" {text}";
        var lowerWord = $" {lower}";
#pragma warning disable CA1304, CA1310, CA1311, CA1862 // see WhereContains
        Expression<Func<string, int>> group = Ascii.IsValid(text)
            ? x => x.ToLower() == lower ? 1 : x.ToLower().StartsWith(lower) ? 2 : x.ToLower().Contains(lowerWord) ? 3 : 4
            : x => x == text || x.ToLower() == lower ? 1 : x.StartsWith(text) || x.ToLower().StartsWith(lower) ? 2 : x.Contains(word) || x.ToLower().Contains(lowerWord) ? 3 : 4;
#pragma warning restore CA1304, CA1310, CA1311, CA1862
        return Expression.Lambda<Func<T, int>>(Replace(group.Body, group.Parameters[0], property.Body), property.Parameters);
    }

    private static Expression Replace(Expression body, ParameterExpression parameter, Expression replacement)
        => new ParameterReplacer(parameter, replacement).Visit(body);

    private sealed class ParameterReplacer(ParameterExpression parameter, Expression replacement) : ExpressionVisitor
    {
        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node) => node == parameter ? replacement : base.Visit(node);
    }
}
