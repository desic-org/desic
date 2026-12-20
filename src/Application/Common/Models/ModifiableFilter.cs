using Desic.Application.Common.Infrastructure;
using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace Desic.Application.Common.Models;

// for entities that derive from ModifiableEntity, see BaseFilter
public abstract record ModifiableFilter : CreatableFilter
{
    [Description(Filters.DescriptionModifiedById)]
    public IReadOnlyList<Guid>? ModifiedById { get; init; }

    [Description(Filters.DescriptionModifiedByTypeKey)]
    public IReadOnlyList<string>? ModifiedByTypeKey { get; init; }

    [Description(Filters.DescriptionModifiedOnMax)]
    public DateTime? ModifiedOnMax { get; init; }

    [Description(Filters.DescriptionModifiedOnMin)]
    public DateTime? ModifiedOnMin { get; init; }

    protected override bool PrintMembers(StringBuilder builder)
    {
        base.PrintMembers(builder);
        builder.Append(CultureInfo.InvariantCulture, $", ModifiedById = {Print(ModifiedById)}, ModifiedByTypeKey = {Print(ModifiedByTypeKey)}, ModifiedOnMax = {ModifiedOnMax:O}, ModifiedOnMin = {ModifiedOnMin:O}");
        return true;
    }
}
