using Desic.Application.Common.Infrastructure;
using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace Desic.Application.Common.Models;

// the filters that all lists whose items have an id share; applied by ApplyCommonFilters, and validated by BaseFilterValidator
// the other filters of a list are in a sealed record that derives from the one that fits the base class of its entity: this one, CreatableFilter, ModifiableFilter or SoftDeletableFilter
public abstract record BaseFilter : Filter
{
    [Description(Filters.DescriptionId)]
    public IReadOnlyList<Guid>? Id { get; init; }

    // the generated ToString only writes the type of a list
    protected override bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"Id = {Print(Id)}");
        return true;
    }

    protected static string Print<T>(IReadOnlyList<T>? values) => values is null ? string.Empty : $"[{string.Join(", ", values)}]";
}
