using Desic.Application.Common.Infrastructure;
using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace Desic.Application.Common.Models;

// for entities that derive from ModifiableEntity, see BaseFilter
public abstract record ModifiableFilter : CreatableFilter
{
    [Description(Filters.DescriptionModifiedOnMax)]
    public DateTime? ModifiedOnMax { get; init; }

    [Description(Filters.DescriptionModifiedOnMin)]
    public DateTime? ModifiedOnMin { get; init; }

    protected override bool PrintMembers(StringBuilder builder)
    {
        base.PrintMembers(builder);
        builder.Append(CultureInfo.InvariantCulture, $", ModifiedOnMax = {ModifiedOnMax:O}, ModifiedOnMin = {ModifiedOnMin:O}");
        return true;
    }
}
