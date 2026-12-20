using Desic.Application.Common.Infrastructure;
using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace Desic.Application.Common.Models;

// for entities that derive from CreatableEntity, see BaseFilter
public abstract record CreatableFilter : BaseFilter
{
    [Description(Filters.DescriptionCreatedById)]
    public IReadOnlyList<Guid>? CreatedById { get; init; }

    [Description(Filters.DescriptionCreatedByTypeKey)]
    public IReadOnlyList<string>? CreatedByTypeKey { get; init; }

    [Description(Filters.DescriptionCreatedOnMax)]
    public DateTime? CreatedOnMax { get; init; }

    [Description(Filters.DescriptionCreatedOnMin)]
    public DateTime? CreatedOnMin { get; init; }

    protected override bool PrintMembers(StringBuilder builder)
    {
        base.PrintMembers(builder);
        builder.Append(CultureInfo.InvariantCulture, $", CreatedById = {Print(CreatedById)}, CreatedByTypeKey = {Print(CreatedByTypeKey)}, CreatedOnMax = {CreatedOnMax:O}, CreatedOnMin = {CreatedOnMin:O}");
        return true;
    }
}
