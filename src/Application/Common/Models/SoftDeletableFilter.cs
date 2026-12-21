using Desic.Application.Common.Infrastructure;
using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace Desic.Application.Common.Models;

// for entities that derive from SoftDeletableEntity and whose deleted records can be requested, see BaseFilter
public abstract record SoftDeletableFilter : ModifiableFilter
{
    // not applied by ApplyCommonFilters but by WithDeleted, which also checks the permission
    [Description(Filters.DescriptionDeleted)]
    [DefaultValue(DeletedItems.Exclude)]
    public DeletedItems Deleted { get; init; }

    protected override bool PrintMembers(StringBuilder builder)
    {
        base.PrintMembers(builder);
        builder.Append(CultureInfo.InvariantCulture, $", Deleted = {Deleted}");
        return true;
    }
}
