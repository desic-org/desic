using Desic.Application.Common.Infrastructure;
using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace Desic.Application.Common.Models;

// for entities that derive from CreatableEntity, see BaseFilter
public abstract record CreatableFilter : BaseFilter
{
    [Description(Filters.DescriptionCreatedOnMax)]
    public DateTime? CreatedOnMax { get; init; }

    [Description(Filters.DescriptionCreatedOnMin)]
    public DateTime? CreatedOnMin { get; init; }

    protected override bool PrintMembers(StringBuilder builder)
    {
        base.PrintMembers(builder);
        builder.Append(CultureInfo.InvariantCulture, $", CreatedOnMax = {CreatedOnMax:O}, CreatedOnMin = {CreatedOnMin:O}");
        return true;
    }
}
